// SPDX-License-Identifier: MPL-2.0

using LibreHardwareMonitor.Avalonia.Monitoring.Models;
using LibreHardwareMonitor.Avalonia.Mvvm.ViewModels;
using LanguageResources = LibreHardwareMonitor.Avalonia.Localization.Resources.Resources;

namespace LibreHardwareMonitor.Avalonia.Mvvm.Services;

/// <summary>
/// Collects what is known about the memory: the timings in use, which the CPU reports, and how each module is built.
/// </summary>
public static class MemoryTable
{
    /// <summary>
    /// The prefix of the hardware properties that hold the memory timings in use, such as "RAM tCL".
    /// </summary>
    public const string PropertyPrefix = "RAM ";

    /// <summary>
    /// The property of a memory module that tells it apart from other hardware.
    /// </summary>
    private const string ModuleProperty = "Memory type";

    /// <summary>
    /// The timings in the order they are usually written, each with the resource name of its description. Timings that
    /// come in variants share one description.
    /// </summary>
    private static readonly (string Name, string Description)[] Timings =
    [
        ("speed", "MemoryDescSpeed"),
        ("tCL", "MemoryDescCl"),
        ("tRCD read", "MemoryDescRcd"),
        ("tRCD write", "MemoryDescRcd"),
        ("tRP", "MemoryDescRp"),
        ("tRAS", "MemoryDescRas"),
        ("tRC", "MemoryDescRc"),
        ("command rate", "MemoryDescCommandRate"),
        ("gear down", "MemoryDescGearDown"),
        ("power down", "MemoryDescPowerDown"),
        ("BGS", "MemoryDescBgs"),
        ("BGS alt", "MemoryDescBgs"),
        ("tRRD S", "MemoryDescRrd"),
        ("tRRD L", "MemoryDescRrd"),
        ("tFAW", "MemoryDescFaw"),
        ("tWTR S", "MemoryDescWtr"),
        ("tWTR L", "MemoryDescWtr"),
        ("tWR", "MemoryDescWr"),
        ("tRTP", "MemoryDescRtp"),
        ("tCWL", "MemoryDescCwl"),
        ("tRFC", "MemoryDescRfc"),
        ("tRFC2", "MemoryDescRfcFgr"),
        ("tRFC4", "MemoryDescRfcFgr"),
        ("tRFCsb", "MemoryDescRfcSb"),
        ("tREFI", "MemoryDescRefi"),
        ("tRDRD SCL", "MemoryDescRdrd"),
        ("tRDRD SC", "MemoryDescRdrd"),
        ("tRDRD SD", "MemoryDescRdrd"),
        ("tRDRD DD", "MemoryDescRdrd"),
        ("tWRWR SCL", "MemoryDescWrwr"),
        ("tWRWR SC", "MemoryDescWrwr"),
        ("tWRWR SD", "MemoryDescWrwr"),
        ("tWRWR DD", "MemoryDescWrwr"),
        ("tRDWR", "MemoryDescRdwr"),
        ("tWRRD", "MemoryDescWrrd"),
        ("tRDRD ban", "MemoryDescBan"),
        ("tWRWR ban", "MemoryDescBan"),
        ("tRCPAGE", "MemoryDescRcpage"),
        ("tCKE", "MemoryDescCke"),
        ("tSTAG", "MemoryDescStag"),
        ("tMOD", "MemoryDescMod"),
        ("tMODPDA", "MemoryDescMod"),
        ("tMRD", "MemoryDescMrd"),
        ("tMRDPDA", "MemoryDescMrd"),
        ("tWRMPR", "MemoryDescWrmpr"),
        ("tPHYWRD", "MemoryDescPhy"),
        ("tPHYWRL", "MemoryDescPhy"),
        ("tPHYRDL", "MemoryDescPhy"),
        ("ProcODT", "MemoryDescProcOdt"),
        ("RttNom", "MemoryDescRtt"),
        ("RttWr", "MemoryDescRtt"),
        ("RttPark", "MemoryDescRtt"),
        ("ClkDrvStr", "MemoryDescDrvStr"),
        ("AddrCmdDrvStr", "MemoryDescDrvStr"),
        ("CsOdtDrvStr", "MemoryDescDrvStr"),
        ("CkeDrvStr", "MemoryDescDrvStr"),
        ("AddrCmdSetup", "MemoryDescSetup"),
        ("CsOdtSetup", "MemoryDescSetup"),
        ("CkeSetup", "MemoryDescSetup")
    ];

    /// <summary>
    /// Gets whether a node has memory details: the timings in use or the build of a module.
    /// </summary>
    /// <param name="node">The node to check, or null.</param>
    /// <returns>True if the node has memory details.</returns>
    public static bool HasMemoryDetails(SensorTreeNodeSnapshot node)
    {
        return node?.Properties != null && (node.Properties.ContainsKey(ModuleProperty) || node.Properties.Keys.Any(IsTiming));
    }

    /// <summary>
    /// Gets whether a hardware property is a memory timing. Those have their own window instead of the details.
    /// </summary>
    /// <param name="property">The property name.</param>
    /// <returns>True for a memory timing.</returns>
    public static bool IsTiming(string property) => property.StartsWith(PropertyPrefix, StringComparison.Ordinal);

    /// <summary>
    /// Gets the timings in use as one line such as "DDR4-3600 16-20-20-36 1T".
    /// </summary>
    /// <param name="properties">The hardware properties.</param>
    /// <returns>The line, or null for hardware that does not report the timings.</returns>
    public static string GetSummary(IReadOnlyDictionary<string, string> properties)
    {
        string Get(string name) => properties.TryGetValue(PropertyPrefix + name, out string value) ? value : null;

        return Get("tCL") == null
            ? null
            : string.Join(" ", new[] { Get("speed"), string.Join("-", new[] { Get("tCL"), Get("tRCD read"), Get("tRP"), Get("tRAS") }.Where(x => x != null)), Get("command rate") }.Where(x => x != null));
    }

    /// <summary>
    /// Collects the timings in use from the hardware that reports them.
    /// </summary>
    /// <param name="roots">The top-level nodes of a snapshot.</param>
    /// <returns>The timings with their descriptions; empty when no hardware reports them.</returns>
    public static IReadOnlyList<MemoryTimingViewModel> GetTimings(IEnumerable<SensorTreeNodeSnapshot> roots)
    {
        IReadOnlyDictionary<string, string> properties = Hardware(roots).FirstOrDefault(node => node.Properties.Keys.Any(IsTiming))?.Properties;
        if (properties == null)
            return [];

        List<MemoryTimingViewModel> timings = [];
        foreach ((string name, string description) in Timings)
        {
            if (properties.TryGetValue(PropertyPrefix + name, out string value))
                timings.Add(new MemoryTimingViewModel(name, value, LanguageResources.ResourceManager.GetString(description, LanguageResources.Culture)));
        }

        // Timings a newer library reports stay visible, without a description.
        timings.AddRange(properties.Where(x => IsTiming(x.Key) && Timings.All(known => PropertyPrefix + known.Name != x.Key))
                                   .Select(x => new MemoryTimingViewModel(x.Key.Substring(PropertyPrefix.Length), x.Value, string.Empty)));

        return timings;
    }

    /// <summary>
    /// Collects the memory modules with their properties.
    /// </summary>
    /// <param name="roots">The top-level nodes of a snapshot.</param>
    /// <returns>The modules in the order of the tree.</returns>
    public static IReadOnlyList<MemoryModuleViewModel> GetModules(IEnumerable<SensorTreeNodeSnapshot> roots)
    {
        return Hardware(roots).Where(node => node.Properties.ContainsKey(ModuleProperty))
                              .Select(node => new MemoryModuleViewModel(node.Name, node.Properties.Select(x => new DetailViewModel(x.Key, x.Value)).ToList()))
                              .ToList();
    }

    /// <summary>
    /// Gets every hardware node with properties, depth first.
    /// </summary>
    private static IEnumerable<SensorTreeNodeSnapshot> Hardware(IEnumerable<SensorTreeNodeSnapshot> nodes)
    {
        foreach (SensorTreeNodeSnapshot node in nodes)
        {
            if (node.Kind == SensorTreeNodeKind.Sensor)
                continue;

            if (node.Kind == SensorTreeNodeKind.Hardware && node.Properties != null)
                yield return node;

            foreach (SensorTreeNodeSnapshot child in Hardware(node.Children))
                yield return child;
        }
    }
}
