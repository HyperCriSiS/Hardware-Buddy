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
    /// Builds the SMART table from the properties of a drive.
    /// </summary>
    /// <param name="properties">The hardware properties, or null.</param>
    /// <returns>One line per attribute, ordered by attribute number. Empty for hardware without SMART data.</returns>
    public static IReadOnlyList<SmartRowViewModel> Build(IReadOnlyDictionary<string, string> properties)
    {
        List<SmartRowViewModel> rows = [];
        if (properties == null)
            return rows;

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

            string normalized = parts.Length == 4
                ? string.Join(" / ", parts.Skip(1).Select(part => part.Substring(part.LastIndexOf(' ') + 1)))
                : null;

            rows.Add(new SmartRowViewModel(id.ToString("X2", CultureInfo.InvariantCulture),
                                           name,
                                           isNvme ? FormatNvme(id, raw) : FormatAta(name, raw, properties),
                                           normalized,
                                           Describe(name)));
        }

        return rows;
    }

    /// <summary>
    /// Gets the description for an attribute name.
    /// </summary>
    private static string Describe(string name)
    {
        foreach ((string words, string description) in Descriptions)
        {
            if (name.Contains(words, StringComparison.OrdinalIgnoreCase))
                return LanguageResources.ResourceManager.GetString(description, LanguageResources.Culture);
        }

        return LanguageResources.SmartDescUnknown;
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
