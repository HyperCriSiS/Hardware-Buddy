// SPDX-License-Identifier: MPL-2.0

using System.Globalization;

namespace LibreHardwareMonitor.Avalonia.Mvvm.Services;

/// <summary>
/// The raw SMART values of a drive on one day.
/// </summary>
/// <param name="Date">The day.</param>
/// <param name="Raw">The raw values by attribute number, as they were last seen on that day.</param>
public sealed record SmartHistoryEntry(DateOnly Date, IReadOnlyDictionary<byte, ulong> Raw);

/// <summary>
/// Keeps the SMART values of each drive with one line per day, so a value that starts to move can be told from one that
/// has been the same for years. The files stay on this computer.
/// </summary>
public sealed class SmartHistory
{
    /// <summary>
    /// Two years of daily lines.
    /// </summary>
    private const int MaxEntries = 730;

    private readonly string _directory;
    private readonly Dictionary<string, (List<SmartHistoryEntry> Entries, DateTime Written)> _drives = new();

    /// <summary>
    /// Initializes the history.
    /// </summary>
    /// <param name="directory">The folder for the files, one per drive.</param>
    public SmartHistory(string directory)
    {
        _directory = directory;
    }

    /// <summary>
    /// Gets or sets the source of the current time.
    /// </summary>
    public Func<DateTime> Clock { get; set; } = () => DateTime.Now;

    /// <summary>
    /// Adds the current SMART values of a drive to its history.
    /// </summary>
    /// <param name="identifier">The hardware identifier of the drive.</param>
    /// <param name="properties">The hardware properties of the drive.</param>
    /// <returns>The history with today as its last line; empty for hardware without SMART values.</returns>
    public IReadOnlyList<SmartHistoryEntry> Record(string identifier, IReadOnlyDictionary<string, string> properties)
    {
        List<SmartTable.Attribute> attributes = SmartTable.Parse(properties);
        if (attributes.Count == 0)
            return [];

        // The identifier is only a position such as "/nvme/1", so the model is part of the name.
        properties.TryGetValue("Model", out string model);
        string key = string.Concat((model + identifier).Select(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '-' ? c : '_')).Trim();
        string path = Path.Combine(_directory, key + ".txt");

        if (!_drives.TryGetValue(key, out (List<SmartHistoryEntry> Entries, DateTime Written) drive))
            drive = (Load(path), DateTime.MinValue);

        Dictionary<byte, ulong> raw = new();
        foreach (SmartTable.Attribute attribute in attributes)
            raw[attribute.Id] = attribute.Raw;

        List<SmartHistoryEntry> entries = drive.Entries;

        // Power-on hours never go back, so lower hours mean another drive of the same model took this place.
        if (attributes.FirstOrDefault(a => a.Name.Contains("power-on hours", StringComparison.OrdinalIgnoreCase)) is { } hours &&
            entries.Count > 0 &&
            entries[^1].Raw.TryGetValue(hours.Id, out ulong before) &&
            before > hours.Raw)
        {
            entries.Clear();
        }

        DateTime now = Clock();
        DateOnly today = DateOnly.FromDateTime(now);
        bool isNewDay = entries.Count == 0 || entries[^1].Date < today;

        if (!isNewDay)
            entries.RemoveAt(entries.Count - 1);

        entries.Add(new SmartHistoryEntry(today, raw));

        if (entries.Count > MaxEntries)
            entries.RemoveAt(0);

        // Today's line is rewritten now and then, so a day that ends with a crash is not lost.
        if (isNewDay || now - drive.Written >= TimeSpan.FromHours(1))
        {
            Save(path, entries);
            drive.Written = now;
        }

        _drives[key] = (entries, drive.Written);
        return entries;
    }

    /// <summary>
    /// Reads a history file. Lines that cannot be read are skipped.
    /// </summary>
    private static List<SmartHistoryEntry> Load(string path)
    {
        List<SmartHistoryEntry> entries = [];

        try
        {
            if (!File.Exists(path))
                return entries;

            // "2026-12-02", then "05=0" for each attribute, separated by tabs.
            foreach (string line in File.ReadLines(path))
            {
                string[] fields = line.Split('\t');
                if (!DateOnly.TryParseExact(fields[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date))
                    continue;

                Dictionary<byte, ulong> raw = new();
                foreach (string field in fields.Skip(1))
                {
                    if (field.Length > 3 &&
                        field[2] == '=' &&
                        byte.TryParse(field.AsSpan(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte id) &&
                        ulong.TryParse(field.AsSpan(3), NumberStyles.None, CultureInfo.InvariantCulture, out ulong value))
                    {
                        raw[id] = value;
                    }
                }

                if (raw.Count > 0 && (entries.Count == 0 || entries[^1].Date < date))
                    entries.Add(new SmartHistoryEntry(date, raw));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Without the file the history starts today.
        }

        return entries;
    }

    /// <summary>
    /// Writes a history file. A failure only costs the history, never the monitoring.
    /// </summary>
    private void Save(string path, List<SmartHistoryEntry> entries)
    {
        try
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllLines(path, entries.Select(entry => entry.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "\t" +
                                                             string.Join("\t", entry.Raw.OrderBy(x => x.Key).Select(x => x.Key.ToString("X2", CultureInfo.InvariantCulture) + "=" + x.Value.ToString(CultureInfo.InvariantCulture)))));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
