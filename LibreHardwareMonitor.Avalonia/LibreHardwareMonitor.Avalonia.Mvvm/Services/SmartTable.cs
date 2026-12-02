// SPDX-License-Identifier: MPL-2.0

using System.Globalization;
using LibreHardwareMonitor.Avalonia.Mvvm.Formatting;
using LibreHardwareMonitor.Avalonia.Mvvm.ViewModels;
using LibreHardwareMonitor.Hardware;
using LanguageResources = LibreHardwareMonitor.Avalonia.Localization.Resources.Resources;

namespace LibreHardwareMonitor.Avalonia.Mvvm.Services;

/// <summary>
/// Turns the SMART properties of a drive into readable lines: values with units and a description of each attribute.
/// </summary>
public static class SmartTable
{
    /// <summary>
    /// The prefix of the hardware properties that hold SMART attributes, such as "SMART 05 Reallocated Sectors Count".
    /// </summary>
    public const string PropertyPrefix = "SMART ";

    /// <summary>
    /// Words in an attribute name and the description that fits them. The first match wins, so the more specific words
    /// come first. Names differ between manufacturers while the numbers overlap, so the name decides, not the number.
    /// </summary>
    private static readonly (string Words, string Description)[] Descriptions =
    [
        ("critical warning", "SmartDescCriticalWarning"),
        ("available spare threshold", "SmartDescSpareThreshold"),
        ("unused reserved", "SmartDescSpare"),
        ("used reserved", "SmartDescUsedReserved"),
        ("spare", "SmartDescSpare"),
        ("reserve", "SmartDescSpare"),
        ("percentage used", "SmartDescPercentageUsed"),
        ("lifetime used", "SmartDescPercentageUsed"),
        ("remaining life", "SmartDescRemainingLife"),
        ("wearout", "SmartDescRemainingLife"),
        ("wear leveling", "SmartDescWearLeveling"),
        ("thermal management", "SmartDescThermalManagement"),
        ("temperature time", "SmartDescTemperatureTime"),
        ("temperature", "SmartDescTemperature"),
        ("read commands", "SmartDescReadCommands"),
        ("write commands", "SmartDescWriteCommands"),
        ("host reads", "SmartDescHostReads"),
        ("read sectors", "SmartDescHostReads"),
        ("lbas read", "SmartDescHostReads"),
        ("host writes", "SmartDescHostWrites"),
        ("write sectors", "SmartDescHostWrites"),
        ("lbas written", "SmartDescHostWrites"),
        ("controller busy", "SmartDescBusyTime"),
        ("power cycle", "SmartDescPowerCycles"),
        ("power-on hours", "SmartDescPowerOnHours"),
        ("unsafe shutdown", "SmartDescUnsafeShutdowns"),
        ("por recovery", "SmartDescUnsafeShutdowns"),
        ("power-off retract", "SmartDescUnsafeShutdowns"),
        ("media and data integrity", "SmartDescMediaErrors"),
        ("error information log", "SmartDescErrorLog"),
        ("reallocated sector", "SmartDescReallocated"),
        ("retired block", "SmartDescReallocated"),
        ("reallocation event", "SmartDescReallocationEvents"),
        ("pending sector", "SmartDescPending"),
        ("uncorrectable", "SmartDescUncorrectable"),
        ("crc error", "SmartDescCrcErrors"),
        ("program fail", "SmartDescProgramFail"),
        ("erase fail", "SmartDescEraseFail"),
        ("bad block", "SmartDescBadBlocks"),
        ("erase count", "SmartDescEraseCount"),
        ("ecc", "SmartDescEcc"),
        ("write error rate", "SmartDescWriteErrorRate"),
        ("read error rate", "SmartDescReadErrorRate"),
        ("seek error", "SmartDescSeekErrorRate"),
        ("spin retry", "SmartDescSpinRetry"),
        ("spin-up", "SmartDescSpinUp"),
        ("spin up", "SmartDescSpinUp"),
        ("start/stop", "SmartDescStartStop"),
        ("load/unload", "SmartDescLoadCycles"),
        ("load cycle", "SmartDescLoadCycles"),
        ("g-sense", "SmartDescShock"),
        ("shock", "SmartDescShock"),
        ("end-to-end", "SmartDescEndToEnd"),
        ("command timeout", "SmartDescCommandTimeout"),
        ("downshift", "SmartDescDownshift")
    ];

    /// <summary>
    /// One SMART attribute as the drive reports it. Normalized is current, worst and threshold, or null on NVMe.
    /// </summary>
    internal sealed record Attribute(byte Id, string Name, ulong Raw, int[] Normalized)
    {
        public bool IsNvme => Normalized == null;
    }

    /// <summary>
    /// Builds the SMART table from the properties of a drive.
    /// </summary>
    /// <param name="properties">The hardware properties, or null.</param>
    /// <param name="history">The history of the drive with today as its last line, or null.</param>
    /// <returns>One line per attribute, ordered by attribute number. Empty for hardware without SMART data.</returns>
    public static IReadOnlyList<SmartRowViewModel> Build(IReadOnlyDictionary<string, string> properties, IReadOnlyList<SmartHistoryEntry> history = null)
    {
        SmartHistoryEntry reference = GetReference(history);

        return Parse(properties).Select(a => new SmartRowViewModel(a.Id.ToString("X2", CultureInfo.InvariantCulture),
                                                                   a.Name,
                                                                   a.IsNvme ? FormatNvme(a.Id, a.Raw) : FormatAta(a.Name, a.Raw, properties),
                                                                   a.IsNvme ? null : string.Join(" / ", a.Normalized),
                                                                   Describe(a.Name),
                                                                   FormatChange(a, reference))).ToList();
    }

    /// <summary>
    /// Gets the day a drive is compared with: the oldest line of the last 30 days, or the last line before them when
    /// the app did not run in that time.
    /// </summary>
    /// <param name="history">The history of the drive with today as its last line, or null.</param>
    /// <returns>The line to compare with, or null when the history starts today.</returns>
    public static SmartHistoryEntry GetReference(IReadOnlyList<SmartHistoryEntry> history)
    {
        if (history == null || history.Count < 2)
            return null;

        DateOnly start = history[^1].Date.AddDays(-30);
        return history.Take(history.Count - 1).FirstOrDefault(entry => entry.Date >= start) ?? history[^2];
    }

    /// <summary>
    /// Formats how far a value moved since the day of comparison. Temperatures and the warning flags are states, not
    /// counters, so they have no change.
    /// </summary>
    private static string FormatChange(Attribute attribute, SmartHistoryEntry reference)
    {
        if (reference == null ||
            !reference.Raw.TryGetValue(attribute.Id, out ulong before) ||
            before == attribute.Raw ||
            attribute.Name.Contains("temperature", StringComparison.OrdinalIgnoreCase) && !attribute.Name.Contains("time", StringComparison.OrdinalIgnoreCase) ||
            attribute is { IsNvme: true, Id: 0xE0 })
        {
            return null;
        }

        ulong difference = attribute.Raw > before ? attribute.Raw - before : before - attribute.Raw;
        return (attribute.Raw > before ? "+" : "\u2212") + (attribute.IsNvme && attribute.Id != 0xEB ? FormatNvme(attribute.Id, difference) : difference.ToString("N0", CultureInfo.CurrentCulture));
    }

    /// <summary>
    /// Descriptions of counters that should stay where they are: a rise within weeks is a warning sign even when the
    /// count itself is small.
    /// </summary>
    private static readonly HashSet<string> RisingIsBad =
    [
        "SmartDescReallocated", "SmartDescReallocationEvents", "SmartDescPending", "SmartDescUncorrectable", "SmartDescProgramFail",
        "SmartDescEraseFail", "SmartDescBadBlocks", "SmartDescUsedReserved", "SmartDescEndToEnd", "SmartDescSpinRetry", "SmartDescMediaErrors"
    ];

    /// <summary>
    /// Rates the health of a drive from its SMART values and says why.
    /// </summary>
    /// <param name="properties">The hardware properties, or null.</param>
    /// <param name="history">The history of the drive with today as its last line, or null.</param>
    /// <returns>The verdict, or null for hardware without SMART data.</returns>
    public static SmartVerdictViewModel Assess(IReadOnlyDictionary<string, string> properties, IReadOnlyList<SmartHistoryEntry> history = null)
    {
        List<Attribute> attributes = Parse(properties);
        if (attributes.Count == 0)
            return null;

        int level = 0;
        List<string> reasons = [];

        // What a warning was raised for. It differs from the reasons where their text changes without news.
        List<string> warned = [];

        void Add(int reasonLevel, string format, params object[] values)
        {
            level = Math.Max(level, reasonLevel);
            reasons.Add(string.Format(CultureInfo.CurrentCulture, format, values));
            warned.Add(reasons[^1]);
        }

        Attribute Nvme(byte id) => attributes.FirstOrDefault(a => a.IsNvme && a.Id == id);

        if (Nvme(0xE0) is { } warning)
        {
            (int Bit, int Level, string Text)[] flags =
            [
                (0, 2, LanguageResources.SmartReasonSpareWarning),
                (1, 1, LanguageResources.SmartReasonTemperatureWarning),
                (2, 2, LanguageResources.SmartReasonReliability),
                (3, 2, LanguageResources.SmartReasonReadOnly),
                (4, 2, LanguageResources.SmartReasonBackup)
            ];

            foreach ((int bit, int flagLevel, string text) in flags)
            {
                if ((warning.Raw >> bit & 1) == 1)
                    Add(flagLevel, text);
            }
        }

        if (Nvme(0xE2) is { } spare && Nvme(0xE3) is { } spareThreshold && spare.Raw <= spareThreshold.Raw)
        {
            Add(spare.Raw < spareThreshold.Raw ? 2 : 1,
                spare.Raw < spareThreshold.Raw ? LanguageResources.SmartReasonSpareBelow : LanguageResources.SmartReasonSpareAt,
                spare.Raw,
                spareThreshold.Raw);
        }

        if (Nvme(0xE4) is { Raw: >= 90 } used)
            Add(1, LanguageResources.SmartReasonUsed, used.Raw);

        if (Nvme(0xED) is { Raw: > 0 } mediaErrors)
            Add(1, LanguageResources.SmartReasonMediaErrors, mediaErrors.Raw);

        // Flash drives replace worn cells as a matter of course; on a hard disk every such sector is damage.
        bool isHardDisk = properties.TryGetValue("Drive type", out string driveType) && driveType == "HDD";

        foreach (Attribute attribute in attributes.Where(a => !a.IsNvme))
        {
            // The threshold is the manufacturer's own line for "about to fail". Zero means the value is only informative.
            if (attribute.Normalized[2] > 0 && attribute.Normalized[0] <= attribute.Normalized[2])
                Add(2, LanguageResources.SmartReasonBelowThreshold, attribute.Name, attribute.Normalized[0], attribute.Normalized[2]);
            else if (isHardDisk && attribute.Id is 0x05 or 0xC5 or 0xC6 && attribute.Raw > 0)
                Add(1, LanguageResources.SmartReasonNonZero, attribute.Name, attribute.Raw);
        }

        // The remaining life as the library works it out from the wear values, such as "5 %".
        if (properties.TryGetValue("Health", out string life) &&
            int.TryParse(life.Split(' ')[0], NumberStyles.None, CultureInfo.InvariantCulture, out int percent) &&
            percent <= 10 &&
            Nvme(0xE4) == null)
        {
            Add(percent <= 1 ? 2 : 1, LanguageResources.SmartReasonLife, life);
        }

        // The library rates more manufacturer specific values than the rules above; its verdict counts as well.
        int libraryLevel = properties.TryGetValue("Health status", out string status) ? status switch { "Good" => 0, "Bad" => 2, _ => 1 } : 0;
        if (libraryLevel > level)
            Add(libraryLevel, LanguageResources.SmartReasonLibrary);

        // What moved since the day of comparison.
        List<string> notes = [];

        if (GetReference(history) is { } reference)
        {
            foreach (Attribute attribute in attributes)
            {
                if (!reference.Raw.TryGetValue(attribute.Id, out ulong before))
                    continue;

                if (attribute.Raw > before && RisingIsBad.Contains(GetDescription(attribute.Name) ?? string.Empty))
                    Add(1, LanguageResources.SmartReasonRisen, attribute.Name, before, attribute.Raw, reference.Date);
                else if (attribute.Raw < before && attribute is { IsNvme: true, Id: 0xE2 })
                    Add(1, LanguageResources.SmartReasonFallen, attribute.Name, before, attribute.Raw, reference.Date);
                else
                    continue;

                // The day of comparison moves on every day; only a new value is news.
                warned[^1] = attribute.Name + " " + attribute.Raw.ToString(CultureInfo.InvariantCulture);
            }

            // The wear over the whole history, which is steadier than a month. A year of history is not needed, but a
            // few days say nothing.
            SmartHistoryEntry first = history[0];
            int days = history[^1].Date.DayNumber - first.Date.DayNumber;
            if (Nvme(0xE4) is { Raw: < 100 } wear && days >= 30 && first.Raw.TryGetValue(0xE4, out ulong wearBefore) && wear.Raw > wearBefore)
                notes.Add(string.Format(CultureInfo.CurrentCulture, LanguageResources.SmartNoteWear, first.Date, (100 - (double)wear.Raw) * days / (wear.Raw - wearBefore) / 365.25));
        }

        if (reasons.Count == 0)
            notes.Insert(0, LanguageResources.SmartReasonNone);

        if (attributes.FirstOrDefault(a => !a.IsNvme && a.Name.Contains("crc error", StringComparison.OrdinalIgnoreCase)) is { Raw: > 0 } crc)
            notes.Add(string.Format(CultureInfo.CurrentCulture, LanguageResources.SmartNoteCrc, crc.Raw));

        return new SmartVerdictViewModel(level, reasons, notes, string.Join("; ", warned));
    }

    /// <summary>
    /// Reads the SMART attributes from the properties of a drive, ordered by attribute number.
    /// </summary>
    internal static List<Attribute> Parse(IReadOnlyDictionary<string, string> properties)
    {
        List<Attribute> attributes = [];
        if (properties == null)
            return attributes;

        foreach (KeyValuePair<string, string> property in properties.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            // "SMART 05 Name" with "raw 0" (NVMe) or "raw 0, value 100, worst 100, threshold 10" (ATA).
            if (!property.Key.StartsWith(PropertyPrefix, StringComparison.Ordinal) || property.Key.Length < PropertyPrefix.Length + 4)
                continue;

            string[] parts = property.Value.Split(", ");
            if (!byte.TryParse(property.Key.AsSpan(PropertyPrefix.Length, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte id) ||
                !parts[0].StartsWith("raw ", StringComparison.Ordinal) ||
                !ulong.TryParse(parts[0].AsSpan(4), NumberStyles.None, CultureInfo.InvariantCulture, out ulong raw))
            {
                continue;
            }

            string name = property.Key.Substring(PropertyPrefix.Length + 3);
            bool isNvme = parts.Length == 1;

            // The NVMe log always has eight temperature sensors; zero means the drive does not have that one.
            if (isNvme && id is >= 0xF1 and <= 0xF8 && raw == 0)
                continue;

            int[] normalized = null;
            if (!isNvme)
            {
                normalized = parts.Skip(1).Select(part => int.TryParse(part.AsSpan(part.LastIndexOf(' ') + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int number) ? number : -1).ToArray();
                if (normalized.Length != 3 || normalized.Contains(-1))
                    continue;
            }

            attributes.Add(new Attribute(id, name, raw, normalized));
        }

        return attributes;
    }

    /// <summary>
    /// Gets the description for an attribute name.
    /// </summary>
    private static string Describe(string name)
    {
        return GetDescription(name) is { } description
            ? LanguageResources.ResourceManager.GetString(description, LanguageResources.Culture)
            : LanguageResources.SmartDescUnknown;
    }

    /// <summary>
    /// Gets the resource name of the description for an attribute name, or null when there is none.
    /// </summary>
    private static string GetDescription(string name)
    {
        return Descriptions.FirstOrDefault(x => name.Contains(x.Words, StringComparison.OrdinalIgnoreCase)).Description;
    }

    /// <summary>
    /// Formats a value of the NVMe health log, whose layout is the same for every drive.
    /// </summary>
    private static string FormatNvme(byte id, ulong raw)
    {
        switch (id)
        {
            case 0xE0:
                return raw == 0 ? LanguageResources.SmartValueNone : "0x" + raw.ToString("X2", CultureInfo.InvariantCulture);
            case 0xE1 or (>= 0xF1 and <= 0xF8):
                // Kelvin.
                return SensorValueFormatter.Format(SensorType.Temperature, raw - 273f);
            case 0xE2 or 0xE3 or 0xE4:
                return string.Format(CultureInfo.CurrentCulture, LanguageResources.SmartPercentFormat, raw);
            case 0xE5 or 0xE6:
                // Units of 1000 sectors of 512 bytes.
                return SensorValueFormatter.Format(SensorType.Data, raw * 512000f);
            case 0xE9 or 0xEF or 0xF0:
                return string.Format(CultureInfo.CurrentCulture, LanguageResources.SmartMinutesFormat, raw);
            case 0xEB:
                return FormatHours(raw);
            case 0xFB or 0xFC:
                return string.Format(CultureInfo.CurrentCulture, LanguageResources.SmartSecondsFormat, raw);
            default:
                return raw.ToString("N0", CultureInfo.CurrentCulture);
        }
    }

    /// <summary>
    /// Formats a raw ATA value. Only the units that are the same on every drive are applied; everything else is a count.
    /// </summary>
    private static string FormatAta(string name, ulong raw, IReadOnlyDictionary<string, string> properties)
    {
        // The unit of the data counters differs between manufacturers. The library knows it and reports the amount.
        foreach (string amount in new[] { "Host writes", "Host reads" })
        {
            if (name.Contains(amount, StringComparison.OrdinalIgnoreCase) && properties.TryGetValue(amount, out string value))
                return value;
        }

        // Some drives store the lowest and highest temperature in the upper bytes, and minutes above the hours.
        if (name.Contains("temperature", StringComparison.OrdinalIgnoreCase))
            return SensorValueFormatter.Format(SensorType.Temperature, raw & 0xFF);

        if (name.Contains("power-on hours", StringComparison.OrdinalIgnoreCase))
            return FormatHours(raw & 0xFFFFFFFF);

        return raw.ToString("N0", CultureInfo.CurrentCulture);
    }

    /// <summary>
    /// Formats hours with the same time in days, which is easier to judge for a drive that ran for years.
    /// </summary>
    private static string FormatHours(ulong hours)
    {
        return string.Format(CultureInfo.CurrentCulture, LanguageResources.SmartHoursFormat, hours, hours / 24);
    }
}
