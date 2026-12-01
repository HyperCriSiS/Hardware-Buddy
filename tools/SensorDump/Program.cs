// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

// Records every sensor of this computer and compares two recordings, to check a library change on real hardware.
//
//   SensorDump dump <file> [report-file]   writes one line per device, device property and sensor; with a second file
//                                          also the full report
//   SensorDump compare <before> <after>    lists devices and sensors that appeared, disappeared or changed their name,
//                                          and steady readings that moved a lot; exit code 1 if anything is listed
//
// Run dump with administrator rights, or most motherboard, CPU and memory sensors are missing. The files stay on this
// computer: they contain device names, and the report also serial numbers.

using System.Globalization;
using System.Text;
using LibreHardwareMonitor.Hardware;

if (args.Length is < 2 or > 3 || args[0] is not ("dump" or "compare") || args[0] == "compare" && args.Length != 3)
{
    Console.Error.WriteLine("Usage: SensorDump dump <file> [report-file] | SensorDump compare <before> <after>");
    return 2;
}

if (args[0] == "dump")
{
    Computer computer = new()
    {
        IsCpuEnabled = true,
        IsGpuEnabled = true,
        IsMemoryEnabled = true,
        IsMotherboardEnabled = true,
        IsControllerEnabled = true,
        IsNetworkEnabled = true,
        IsStorageEnabled = true,
        IsPsuEnabled = true,
        IsBatteryEnabled = true
    };

    computer.Open();

    // Rates and clocks need two samples, and some sensors only appear with their first value.
    for (int i = 0; i < 3; i++)
    {
        foreach (IHardware hardware in computer.Hardware)
            Update(hardware);

        Thread.Sleep(1000);
    }

    StringBuilder text = new();
    foreach (IHardware hardware in computer.Hardware)
        Write(text, hardware);

    File.WriteAllText(args[1], text.ToString());
    if (args.Length == 3)
        File.WriteAllText(args[2], computer.GetReport());

    computer.Close();
    return 0;
}

Dictionary<string, string[]> before = Read(args[1]);
Dictionary<string, string[]> after = Read(args[2]);
int differences = 0;

foreach (string identifier in before.Keys.Union(after.Keys).OrderBy(x => x, StringComparer.Ordinal))
{
    before.TryGetValue(identifier, out string[] old);
    after.TryGetValue(identifier, out string[] now);
    string difference = old == null ? "added    " + now[2]
        : now == null ? "removed  " + old[2]
        : old[2] != now[2] ? "renamed  " + old[2] + " -> " + now[2]
        : Moved(old, now) ? "value    " + now[2] + ": " + old[3] + " -> " + now[3]
        : null;

    if (difference != null)
    {
        Console.WriteLine(identifier + "  " + difference);
        differences++;
    }
}

Console.WriteLine(differences + " difference(s).");
return differences == 0 ? 0 : 1;

static void Update(IHardware hardware)
{
    hardware.Update();
    foreach (IHardware subHardware in hardware.SubHardware)
        Update(subHardware);
}

// One line per device, device property or sensor: identifier, type, name, value.
static void Write(StringBuilder text, IHardware hardware)
{
    text.AppendLine(string.Join("\t", hardware.Identifier, hardware.HardwareType, hardware.Name, string.Empty));
    foreach (KeyValuePair<string, string> property in hardware.Properties.OrderBy(x => x.Key, StringComparer.Ordinal))
        text.AppendLine(string.Join("\t", hardware.Identifier + "#" + property.Key, "Property", property.Key, property.Value));

    foreach (ISensor sensor in hardware.Sensors.OrderBy(x => x.Identifier.ToString(), StringComparer.Ordinal))
        text.AppendLine(string.Join("\t", sensor.Identifier, sensor.SensorType, sensor.Name, sensor.Value?.ToString("0.###", CultureInfo.InvariantCulture)));

    foreach (IHardware subHardware in hardware.SubHardware)
        Write(text, subHardware);
}

static Dictionary<string, string[]> Read(string file)
{
    Dictionary<string, string[]> lines = [];
    foreach (string line in File.ReadLines(file))
    {
        string[] fields = line.Split('\t');
        if (fields.Length == 4)
            lines[fields[0]] = fields;
    }

    return lines;
}

// Voltages, temperatures, timings and levels are steady between two runs; a change by more than a third is a different
// scaling or source rather than noise. Loads, clocks, fans and rates move too much to compare.
static bool Moved(string[] before, string[] after)
{
    // Properties are fixed facts, except the SMART table, whose counters move all the time.
    if (before[1] == "Property")
        return before[3] != after[3] && !before[2].StartsWith("SMART ", StringComparison.Ordinal);

    if (before[1] is not ("Voltage" or "Temperature" or "Timing" or "Level"))
        return false;

    if (!double.TryParse(before[3], CultureInfo.InvariantCulture, out double old) || !double.TryParse(after[3], CultureInfo.InvariantCulture, out double now))
        return before[3] != after[3];

    return Math.Abs(now - old) > Math.Max(Math.Abs(old), Math.Abs(now)) / 3;
}
