// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Management;

namespace LibreHardwareMonitor.Hardware.Cpu;

/// <summary>
/// Reads the electrical memory settings of AMD boards with DDR4 that no register of the memory controller holds:
/// termination and drive strengths. The firmware offers them through its WMI class AMD_ACPI.
/// </summary>
internal static class AmdBiosMemory
{
    /// <summary>
    /// The one firmware function this class ever runs. The firmware lists its functions by name with their numbers;
    /// the number is taken from that list, never from here. Nothing is run unless the lists are well formed and name
    /// exactly one number for this name that no other name shares: see <see cref="SelectReadFunction" />. The same
    /// class offers functions that change settings, so no other name may ever be added without the same care.
    /// </summary>
    private const string ReadFunction = "Get APCB Config";

    /// <summary>
    /// How long the firmware may take to answer. Without a limit a stuck WMI service would stop all sensor updates.
    /// </summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private static readonly object _lock = new();
    private static bool _isRead;
    private static byte[] _config;

    /// <summary>
    /// Adds the settings to the properties of the CPU.
    /// </summary>
    /// <param name="properties">The properties to add to.</param>
    /// <param name="cl">The CAS latency in use, to recognize the layout of the data.</param>
    /// <param name="ras">The tRAS in use.</param>
    /// <param name="rp">The tRP in use.</param>
    public static void AddProperties(IDictionary<string, string> properties, uint cl, uint ras, uint rp)
    {
        lock (_lock)
        {
            // The settings only change with a restart, so the firmware is asked once. A failed attempt is final as
            // well: the read function never runs twice in one process.
            if (!_isRead)
            {
                _isRead = true;

                try
                {
                    _config = Read();
                }
                catch (Exception)
                {
                    // The firmware of other boards does not have the class or the function.
                }
            }
        }

        AddProperties(properties, _config, cl, ras, rp);
    }

    /// <summary>
    /// Decodes the settings. The data also repeats the main timings; if they are not where they are expected, the
    /// firmware uses another layout and nothing is shown.
    /// </summary>
    internal static void AddProperties(IDictionary<string, string> properties, byte[] config, uint cl, uint ras, uint rp)
    {
        // With gear down mode an odd CAS latency is in effect as the next even one.
        if (config == null || config.Length < 93 || (config[22] != cl && config[22] + 1 != cl) || config[25] != ras || config[26] != rp)
            return;

        // A termination of zero means the firmware did not fill in this part.
        if (config[33] == 0)
            return;

        // The timings prove where the timings are, not where the settings are. So the settings are only shown if every
        // one of them is a code that exists: a table that is laid out differently gives nothing instead of some lines.
        Dictionary<string, string> settings = new();

        void Add(string name, string value)
        {
            settings["RAM " + name] = value;
        }

        // The DDR4 encodings: a code stands for a resistance, as a value or as a fraction of RZQ = 240 ohm.
        string Ohm(double value) => value.ToString("0.#", CultureInfo.InvariantCulture) + " Ω";
        string Rzq(int divisor) => "RZQ/" + divisor.ToString(CultureInfo.InvariantCulture) + " (" + Ohm(240.0 / divisor) + ")";

        Add("ProcODT", config[33] switch
        {
            0 => "Hi-Z",
            1 => Ohm(480),
            2 => Ohm(240),
            3 => Ohm(160),
            8 => Ohm(120),
            9 => Ohm(96),
            10 => Ohm(80),
            11 => Ohm(68.6),
            24 => Ohm(60),
            25 => Ohm(53.3),
            26 => Ohm(48),
            27 => Ohm(43.6),
            56 => Ohm(40),
            57 => Ohm(36.9),
            58 => Ohm(34.3),
            59 => Ohm(32),
            62 => Ohm(30),
            63 => Ohm(28.2),
            _ => null
        });

        int[] rttDivisors = [0, 4, 2, 6, 1, 5, 3, 7];
        string Rtt(byte code) => code >= rttDivisors.Length ? null : code == 0 ? "Disabled" : Rzq(rttDivisors[code]);

        Add("RttNom", Rtt(config[65]));
        Add("RttWr", config[66] switch
        {
            0 => "Off",
            1 => Rzq(2),
            2 => Rzq(1),
            3 => "Hi-Z",
            4 => Rzq(3),
            _ => null
        });
        Add("RttPark", Rtt(config[67]));

        string DriveStrength(byte code) => code switch
        {
            0 => Ohm(120),
            1 => Ohm(60),
            3 => Ohm(40),
            7 => Ohm(30),
            15 => Ohm(24),
            31 => Ohm(20),
            _ => null
        };

        Add("ClkDrvStr", DriveStrength(config[89]));
        Add("AddrCmdDrvStr", DriveStrength(config[90]));
        Add("CsOdtDrvStr", DriveStrength(config[91]));
        Add("CkeDrvStr", DriveStrength(config[92]));

        string Setup(byte value) => value > 63 ? null : value.ToString(CultureInfo.InvariantCulture);

        Add("AddrCmdSetup", Setup(config[86]));
        Add("CsOdtSetup", Setup(config[87]));
        Add("CkeSetup", Setup(config[88]));

        if (settings.Values.Contains(null))
            return;

        foreach (KeyValuePair<string, string> setting in settings)
            properties[setting.Key] = setting.Value;
    }

    /// <summary>
    /// Asks the firmware for its memory configuration.
    /// </summary>
    /// <returns>The data, or null if the firmware does not offer it.</returns>
    private static byte[] Read()
    {
        if (Software.OperatingSystem.IsUnix)
            return null;

        using ManagementObjectSearcher searcher = new("root\\WMI", "SELECT * FROM AMD_ACPI", new EnumerationOptions { Timeout = Timeout });
        using ManagementObjectCollection instances = searcher.Get();

        foreach (ManagementBaseObject instance in instances)
        {
            using (instance)
            {
                if (instance is not ManagementObject firmware || FindReadFunction(firmware) is not { } function)
                    continue;

                // The function number, then an argument of zero.
                byte[] input = new byte[8];
                BitConverter.GetBytes(function).CopyTo(input, 0);

                using ManagementBaseObject parameters = firmware.GetMethodParameters("RunCommand");
                parameters["Inbuf"] = input;

                using ManagementBaseObject output = firmware.InvokeMethod("RunCommand", parameters, new InvokeMethodOptions { Timeout = Timeout });
                return (output?["Outbuf"] as ManagementBaseObject)?["Result"] as byte[];
            }
        }

        return null;
    }

    /// <summary>
    /// Looks up the number of the read function in the lists of functions the firmware offers.
    /// </summary>
    /// <returns>The number, or null if the firmware does not offer the function or its lists are not trusted.</returns>
    private static uint? FindReadFunction(ManagementObject firmware)
    {
        List<(uint[] Numbers, string[] Names, int Length)> lists = [];

        foreach (string list in new[] { "GetObjectID", "GetObjectID2" })
        {
            try
            {
                using ManagementBaseObject output = firmware.InvokeMethod(list, null, new InvokeMethodOptions { Timeout = Timeout });

                if (output?["pack"] is ManagementBaseObject pack)
                    lists.Add((pack["ID"] as uint[], pack["IDString"] as string[], Convert.ToInt32(pack["Length"], CultureInfo.InvariantCulture)));
            }
            catch (ManagementException)
            {
                // Not every firmware has the second list.
            }
        }

        return SelectReadFunction(lists);
    }

    /// <summary>
    /// Picks the number of the read function from the lists of the firmware. A number is only returned if nothing
    /// about the lists is odd, because a wrong number could be a function that changes a setting: every list has as
    /// many numbers as names, the name stands for exactly one number, that number is not zero, and no other name has
    /// it.
    /// </summary>
    /// <param name="lists">The lists: numbers, names and how many entries the firmware says are valid.</param>
    /// <returns>The number, or null.</returns>
    internal static uint? SelectReadFunction(IEnumerable<(uint[] Numbers, string[] Names, int Length)> lists)
    {
        List<(uint Number, string Name)> functions = [];

        foreach ((uint[] numbers, string[] names, int length) in lists)
        {
            if (numbers == null || names == null || numbers.Length != names.Length || length < 0 || length > names.Length)
                return null;

            // The valid entries end at the given length or at the first empty name.
            for (int i = 0; i < length && !string.IsNullOrEmpty(names[i]); i++)
                functions.Add((numbers[i], names[i]));
        }

        uint[] found = functions.Where(x => x.Name == ReadFunction).Select(x => x.Number).Distinct().ToArray();

        return found.Length == 1 && found[0] != 0 && functions.All(x => x.Number != found[0] || x.Name == ReadFunction) ? found[0] : null;
    }
}
