// SPDX-License-Identifier: MPL-2.0

using LibreHardwareMonitor.Avalonia.Monitoring.Models;
using LibreHardwareMonitor.Avalonia.Mvvm.Formatting;
using LibreHardwareMonitor.Avalonia.Mvvm.ViewModels;
using LibreHardwareMonitor.Hardware;
using LanguageResources = LibreHardwareMonitor.Avalonia.Localization.Resources.Resources;

namespace LibreHardwareMonitor.Avalonia.Mvvm.Services;

/// <summary>
/// Picks the few values of a hardware that say how it is doing right now, for the details.
/// </summary>
public static class HardwareSummary
{
    /// <summary>
    /// The most rows a hardware without its own list shows.
    /// </summary>
    private const int MaxFallbackRows = 10;

    private static readonly (SensorType Type, string[] Names)[] Gpu =
    [
        (SensorType.Load, ["GPU Core", "D3D 3D"]),
        (SensorType.Temperature, ["GPU Core", "GPU Hot Spot"]),
        (SensorType.Power, ["GPU Package", "GPU Total", "GPU Power"]),
        (SensorType.Fan, ["GPU Fan"]),
        (SensorType.Data, ["GPU Memory Used"]),
        (SensorType.Data, ["GPU Memory Total"])
    ];

    /// <summary>
    /// The sensors to show per kind of hardware, in order. Each entry is one row: the first of the names that the
    /// hardware has. The names are those the library gives the sensors.
    /// </summary>
    private static readonly Dictionary<HardwareType, (SensorType Type, string[] Names)[]> Picks = new()
    {
        [HardwareType.Cpu] =
        [
            (SensorType.Load, ["CPU Total"]),
            (SensorType.Temperature, ["Core (Tctl/Tdie)", "CPU Package", "Core Max", "Core Average"]),
            (SensorType.Power, ["Package", "CPU Package"]),
            (SensorType.Clock, ["Cores (Average)"]),
            (SensorType.Voltage, ["Core (SVI2 TFN)", "CPU Core"])
        ],
        [HardwareType.GpuNvidia] = Gpu,
        [HardwareType.GpuAmd] = Gpu,
        [HardwareType.GpuIntel] = Gpu,
        [HardwareType.Memory] =
        [
            (SensorType.Load, ["Memory"]),
            (SensorType.Data, ["Memory Used"]),
            (SensorType.Data, ["Memory Available"])
        ],
        [HardwareType.Storage] =
        [
            (SensorType.Temperature, ["Temperature"]),
            (SensorType.Level, ["Life", "Available Spare"]),
            (SensorType.Load, ["Used Space"]),
            (SensorType.Data, ["Free Space"])
        ]
    };

    /// <summary>
    /// The measurements that are named by their kind when a hardware shows only one of them, such as "Temperature"
    /// instead of "Core (Tctl/Tdie)". Other sensors need their own name to be understood. Each has a text named
    /// "Summary" plus the kind.
    /// </summary>
    /// <remarks>The used space of a drive counts as a load in the library, but is not one to the reader.</remarks>
    private static readonly SensorType[] NamedByKind = [SensorType.Load, SensorType.Temperature, SensorType.Power, SensorType.Clock, SensorType.Voltage, SensorType.Fan];

    /// <summary>
    /// Gets the summary rows of a hardware.
    /// </summary>
    /// <param name="hardware">The hardware node with its sensors and child devices.</param>
    /// <returns>The rows; empty if the hardware has none of the values a summary shows.</returns>
    public static IReadOnlyList<DetailViewModel> GetRows(SensorTreeNodeSnapshot hardware)
    {
        List<SensorTreeNodeSnapshot> sensors = [];
        Collect(hardware, sensors);

        List<SensorTreeNodeSnapshot> rows;

        if (hardware.HardwareType is { } type && Picks.TryGetValue(type, out (SensorType Type, string[] Names)[] picks))
        {
            rows = picks.Select(pick => pick.Names.Select(name => sensors.FirstOrDefault(sensor => sensor.SensorType == pick.Type && sensor.DefaultName == name)).FirstOrDefault(sensor => sensor != null))
                        .Where(sensor => sensor != null)
                        .ToList();
        }
        else
        {
            // Unknown hardware, such as a mainboard with its chips: what gets warm, what turns and what it draws. A fan
            // header with nothing on it is left out, and a value that two chips measure is shown once. Inputs nobody
            // has named yet, such as "Temperature #4", often measure nothing; they only count if no input has a name.
            rows = new[] { SensorType.Temperature, SensorType.Fan, SensorType.Power }
                   .SelectMany(kind => sensors.Where(sensor => sensor.SensorType == kind && (kind != SensorType.Fan || sensor.Value > 0))
                                              .GroupBy(sensor => sensor.Name.Contains('#'))
                                              .OrderBy(group => group.Key)
                                              .Take(1)
                                              .SelectMany(group => group))
                   .DistinctBy(sensor => (sensor.SensorType, sensor.Name))
                   .Take(MaxFallbackRows)
                   .ToList();
        }

        return rows.Select(sensor => new DetailViewModel(
                               NamedByKind.Contains(sensor.SensorType.Value) && hardware.HardwareType != HardwareType.Storage && rows.Count(other => other.SensorType == sensor.SensorType) == 1
                                   ? LanguageResources.ResourceManager.GetString("Summary" + sensor.SensorType.Value, LanguageResources.Culture)
                                   : sensor.Name,
                               SensorValueFormatter.Format(sensor.SensorType, sensor.Value, sensor.IsTemperatureDifference)))
                   .ToList();
    }

    /// <summary>
    /// Finds a node by its identifier.
    /// </summary>
    /// <param name="nodes">The nodes to search, with everything below them.</param>
    /// <param name="identifier">The identifier to look for.</param>
    /// <returns>The node, or null.</returns>
    public static SensorTreeNodeSnapshot Find(IEnumerable<SensorTreeNodeSnapshot> nodes, string identifier)
    {
        foreach (SensorTreeNodeSnapshot node in nodes)
        {
            if (node.Identifier == identifier)
                return node;

            if (Find(node.Children, identifier) is { } found)
                return found;
        }

        return null;
    }

    private static void Collect(SensorTreeNodeSnapshot node, List<SensorTreeNodeSnapshot> sensors)
    {
        foreach (SensorTreeNodeSnapshot child in node.Children)
        {
            if (child.Kind == SensorTreeNodeKind.Sensor && child.Value.HasValue && !child.IsAdvanced)
                sensors.Add(child);
            else
                Collect(child, sensors);
        }
    }
}
