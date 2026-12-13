// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Management;
using System.Text;
using LibreHardwareMonitor.KernelDriver;

namespace LibreHardwareMonitor.Hardware.Cpu;

internal sealed class Amd17Cpu : AmdCpu
{
    private readonly Processor _processor;
    private readonly Dictionary<SensorType, int> _sensorTypeIndex;
    private readonly RyzenSMU _smu;
    private readonly IAmdFamily17 _amdFamily17;

    public Amd17Cpu(int processorIndex, CpuId[][] cpuId, ISettings settings) : base(processorIndex, cpuId, settings)
    {
        _amdFamily17 = HardwareDriver.Instance.CreateAmdFamily17();

        _sensorTypeIndex = new Dictionary<SensorType, int>();
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            _sensorTypeIndex.Add(type, 0);
        }

        _sensorTypeIndex[SensorType.Load] = _active.Count(x => x.SensorType == SensorType.Load);

        _smu = new RyzenSMU();

        // Add all numa nodes.
        // Register ..1E_2, [10:8] + 1
        _processor = new Processor(this);

        // Add all numa nodes.
        int coreId = 0;
        int lastCoreId = -1; // Invalid id.

        // Ryzen 3000's skip some core ids.
        // So start at 1 and count upwards when the read core changes.
        foreach (CpuId thread in cpuId.SelectMany(x => x).OrderBy(x => x.ExtData[0x1e, 1] & 0xFF))
        {
            // CPUID_Fn8000001E_EBX, Register ..1E_1, [7:0]
            // threads per core =  CPUID_Fn8000001E_EBX[15:8] + 1
            // CoreId: core ID =  CPUID_Fn8000001E_EBX[7:0]
            int coreIdRead = (int)(thread.ExtData[0x1e, 1] & 0xff);

            // CPUID_Fn8000001E_ECX, Node Identifiers, Register ..1E_2
            // NodesPerProcessor =  CPUID_Fn8000001E_ECX[10:8]
            // nodeID =  CPUID_Fn8000001E_ECX[7:0]
            int nodeId = (int)(thread.ExtData[0x1e, 2] & 0xff);

            if (coreIdRead != lastCoreId)
            {
                coreId++;
            }

            lastCoreId = coreIdRead;

            _processor.AppendThread(thread, nodeId, coreId);
        }

        Update();
    }

    /// <summary>
    /// Adds the DRAM timings of the memory controller on Zen, Zen+, Zen 2 and Zen 3 CPUs with DDR4, which all share one
    /// register layout. The values are read from the UMC timing registers. Keys start with "RAM ", which user interfaces
    /// may treat as advanced.
    /// </summary>
    public override IDictionary<string, string> Properties
    {
        get
        {
            IDictionary<string, string> properties = base.Properties;

            // The registers are read over SMN of the first node, so only the first processor reports them.
            if (Index != 0 || !(HasDdr4Controller && HasDdr4Modules.Value) && !HasDdr5Controller)
                return properties;

            try
            {
                if (HasDdr4Controller)
                    AddMemoryTimings(properties);
                else
                    AddDdr5MemoryTimings(properties);
            }
            catch (Exception)
            {
                // Timings are optional, for example without the PawnIO driver.
            }

            return properties;
        }
    }

    /// <summary>
    /// Gets whether the CPU has a DDR4 memory controller: family 17h up to Mendocino, except the 4700S with GDDR6, and
    /// the family 19h ones before Zen 4 (Milan, Chagall, Vermeer, Cezanne). Van Gogh, Mendocino, Rembrandt and Zen 4 use
    /// DDR5 or LPDDR5 with another layout.
    /// </summary>
    private bool HasDdr4Controller => _family == 0x17 && _model < 0x90 && _model != 0x47 ||
                                      _family == 0x19 && (_model < 0x10 || _model is >= 0x20 and < 0x30 || _model is >= 0x50 and < 0x60);

    /// <summary>
    /// Gets whether the firmware reports only DDR4 modules. Laptops with soldered LPDDR4 share the controller, but not
    /// the meaning of every register. Without the information, for example outside Windows, DDR4 is assumed.
    /// </summary>
    private static readonly Lazy<bool> HasDdr4Modules = new(() =>
    {
        try
        {
            using ManagementObjectSearcher searcher = new("SELECT SMBIOSMemoryType FROM Win32_PhysicalMemory");
            // SMBIOS memory type 26 is DDR4; 0 and 2 mean the firmware does not say.
            return searcher.Get().Cast<ManagementBaseObject>().All(module => Convert.ToUInt32(module["SMBIOSMemoryType"], CultureInfo.InvariantCulture) is 26 or 0 or 2);
        }
        catch (Exception)
        {
            return true;
        }
    });

    /// <summary>
    /// Finds the first memory channel that is in use, out of up to eight on Threadripper and EPYC. A channel is in use
    /// when it is not disabled (bit 19 of 0xDF0) and one of its modules has a chip select enabled.
    /// </summary>
    /// <returns>The SMN offset of the channel, or null if none is found.</returns>
    private uint? FindMemoryChannel()
    {
        for (uint channel = 0; channel < 8 * 0x100000; channel += 0x100000)
        {
            uint disable = ReadSmnLocked(0x50000 + channel + 0xDF0);
            if (disable != 0xFFFFFFFF && (disable & (1 << 19)) == 0 &&
                ((ReadSmnLocked(0x50000 + channel) | ReadSmnLocked(0x50000 + channel + 0x08)) & 1) != 0)
            {
                return channel;
            }
        }

        return null;
    }

    /// <summary>
    /// Reads a register over SMN under the PCI bus lock, because other programs reach SMN through the same index and data
    /// registers and a read in between would return another register. If the lock is not free in time, the read throws
    /// and the remaining timings are left out.
    /// </summary>
    private uint ReadSmnLocked(uint address)
    {
        if (!Mutexes.WaitPciBus(100))
            throw new TimeoutException("The PCI bus is busy.");

        try
        {
            if (!_amdFamily17.TryReadSmn(address, out uint value))
                throw new System.IO.IOException("The SMN register could not be read.");

            return value;
        }
        finally
        {
            Mutexes.ReleasePciBus();
        }
    }

    /// <summary>
    /// Gets whether the CPU has a DDR5 memory controller with the Zen 4 register layout, which Linux reads the same way:
    /// family 19h Genoa and Storm Peak (10h to 1Fh), Raphael, Dragon Range, Phoenix and Hawk Point (60h to 7Fh), Bergamo
    /// and Siena (A0h to AFh), and family 1Ah (Zen 5). MI300 (19h 90h to 9Fh) has its HBM memory elsewhere.
    /// </summary>
    private bool HasDdr5Controller => _family == 0x1A ||
                                      _family == 0x19 && _model is (>= 0x10 and < 0x20) or (>= 0x60 and < 0x80) or (>= 0xA0 and < 0xB0);

    /// <summary>
    /// Adds the DRAM timings of a DDR5 memory controller. The layout follows DDR4 in most registers, with wider fields,
    /// one set of timing registers per memory P-state and one tRFC register per chip select.
    /// </summary>
    private void AddDdr5MemoryTimings(IDictionary<string, string> properties)
    {
        if (FindMemoryChannel() is not { } channel)
            return;

        // The registers 0x200 to 0x2DF exist once per memory P-state, 0x100 apart. The P-state in use is in 0xD6C.
        uint pstate = ReadUmc(channel, 0xD6C) & 0x7;
        uint set = pstate is >= 1 and <= 3 && (ReadUmc(channel, 0x200 + pstate * 0x100) & 0xFFFF) != 0 ? pstate * 0x100 : 0;

        uint config = Read(0x200);
        uint timing1 = Read(0x204);
        uint timing2 = Read(0x208);

        uint clock = config & 0xFFFF;
        uint cl = timing1 & 0x3F;
        uint ras = (timing1 >> 8) & 0x7F;
        uint rc = timing2 & 0xFF;
        uint rp = (timing2 >> 16) & 0x3F;

        // Show nothing unless the values can be DDR5 timings, so a different register layout shows no nonsense. The
        // register holds the memory clock in MHz. LPDDR5 runs its data on WCK, at a ratio other than 0, and has other
        // timings under some of the same names. A register that cannot be read gives all ones.
        if (((config >> 26) & 0x3) != 0 || clock is < 1600 or > 6000 || cl < 16 || rp < 16 || ras < 24 || rc < ras)
            return;

        properties["RAM speed"] = string.Format(CultureInfo.InvariantCulture, "DDR5-{0}", clock * 2);

        void Add(string name, uint value) => properties["RAM " + name] = value.ToString(CultureInfo.InvariantCulture);
        uint Field(uint register, int shift, uint mask) => (register >> shift) & mask;

        Add("tCL", cl);
        Add("tRCD read", Field(timing1, 16, 0x3F));
        Add("tRCD write", Field(timing1, 24, 0x3F));
        Add("tRP", rp);
        Add("tRAS", ras);
        Add("tRC", rc);
        properties["RAM command rate"] = ((config >> 17) & 1) == 1 ? "2T" : "1T";
        properties["RAM gear down"] = OnOff(config, 18);
        properties["RAM power down"] = OnOff(ReadUmc(channel, 0x12C), 28);

        uint timing3 = Read(0x20C);
        uint timing5 = Read(0x214);
        Add("tRRD S", Field(timing3, 0, 0x1F));
        Add("tRRD L", Field(timing3, 8, 0x1F));
        Add("tRTP", Field(timing3, 24, 0x1F));
        Add("tFAW", Field(Read(0x210), 0, 0xFF));
        Add("tCWL", Field(timing5, 0, 0x3F));
        Add("tWTR S", Field(timing5, 8, 0x1F));
        Add("tWTR L", Field(timing5, 16, 0x7F));
        Add("tWR", Field(Read(0x218), 0, 0xFF));

        uint readRead = Read(0x220);
        uint writeWrite = Read(0x224);
        uint turnaround = Read(0x228);
        Add("tRDRD SCL", Field(readRead, 24, 0x3F));
        Add("tRDRD SC", Field(readRead, 16, 0xF));
        Add("tRDRD SD", Field(readRead, 8, 0xF));
        Add("tRDRD DD", Field(readRead, 0, 0xF));
        Add("tWRWR SCL", Field(writeWrite, 24, 0x3F));
        Add("tWRWR SC", Field(writeWrite, 16, 0xF));
        Add("tWRWR SD", Field(writeWrite, 8, 0x3F));
        Add("tWRWR DD", Field(writeWrite, 0, 0xF));
        Add("tRDWR", Field(turnaround, 8, 0x3F));
        Add("tWRRD", Field(turnaround, 0, 0xF));
        Add("tRDRD ban", readRead >> 30);
        Add("tWRWR ban", writeWrite >> 30);

        uint modeRegister = Read(0x234);
        uint phy = Read(0x258);
        Add("tREFI", Field(Read(0x230), 0, 0xFFFF));
        Add("tCKE", Field(Read(0x254), 24, 0x1F));
        Add("tSTAG", Field(Read(0x250), 16, 0x7FF));
        Add("tMOD", Field(modeRegister, 8, 0x3F));
        Add("tMODPDA", Field(modeRegister, 24, 0x3F));
        Add("tMRD", Field(modeRegister, 0, 0x3F));
        Add("tMRDPDA", Field(modeRegister, 16, 0x3F));
        Add("tWRMPR", Field(Read(0x28C), 24, 0x3F));
        Add("tPHYWRD", Field(phy, 24, 0x7));
        Add("tPHYWRL", Field(phy, 8, 0xFF));
        Add("tPHYRDL", Field(phy, 16, 0xFF));

        // tRFC has one register per chip select, with the normal and the fine granularity refresh time, and so has
        // tRFCsb, the time of a same-bank refresh. The first chip select in use with a plausible tRFC gives them.
        for (uint cs = 0; cs < 4; cs++)
        {
            if ((ReadUmc(channel, 4 * cs) & 1) == 0 && (ReadUmc(channel, 0x10 + 4 * cs) & 1) == 0)
                continue;

            uint rfcRegister = Read(0x260 + 4 * cs);
            if (Field(rfcRegister, 0, 0xFFFF) is < 50 or > 4000)
                continue;

            Add("tRFC", Field(rfcRegister, 0, 0xFFFF));
            Add("tRFC2", Field(rfcRegister, 16, 0xFFFF));

            uint sameBank = Field(Read(0x2C0 + 4 * cs), 0, 0x7FF);
            if (sameBank != 0)
                Add("tRFCsb", sameBank);

            break;
        }

        uint Read(uint register) => ReadUmc(channel, set + register);
        uint ReadUmc(uint channelOffset, uint register) => ReadSmnLocked(0x50000 + channelOffset + register);
        static string OnOff(uint register, int bit) => ((register >> bit) & 1) == 1 ? "On" : "Off";
    }

    private void AddMemoryTimings(IDictionary<string, string> properties)
    {
        if (FindMemoryChannel() is not { } channel)
            return;

        uint config = ReadUmc(channel, 0x200);
        uint timing1 = ReadUmc(channel, 0x204);
        uint timing2 = ReadUmc(channel, 0x208);
        uint timing3 = ReadUmc(channel, 0x20C);
        uint timing4 = ReadUmc(channel, 0x210);
        uint timing5 = ReadUmc(channel, 0x214);
        uint timing6 = ReadUmc(channel, 0x218);

        uint cl = timing1 & 0x3F;
        uint ras = (timing1 >> 8) & 0x7F;
        uint rcdRead = (timing1 >> 16) & 0x3F;
        uint rcdWrite = (timing1 >> 24) & 0x3F;
        uint rc = timing2 & 0xFF;
        uint rp = (timing2 >> 16) & 0x3F;

        // Reject values that cannot be DDR4 timings, so a different register layout shows nothing instead of nonsense.
        if (cl is < 8 or > 40 || rp is < 8 or > 40 || ras < 16 || rc < ras)
            return;

        double speed = (config & 0x7F) / 3.0 * 200;
        if (speed is >= 1600 and <= 6000)
            properties["RAM speed"] = string.Format(CultureInfo.InvariantCulture, "DDR4-{0:0}", speed);

        properties["RAM tCL"] = cl.ToString(CultureInfo.InvariantCulture);
        properties["RAM tRCD read"] = rcdRead.ToString(CultureInfo.InvariantCulture);
        properties["RAM tRCD write"] = rcdWrite.ToString(CultureInfo.InvariantCulture);
        properties["RAM tRP"] = rp.ToString(CultureInfo.InvariantCulture);
        properties["RAM tRAS"] = ras.ToString(CultureInfo.InvariantCulture);
        properties["RAM tRC"] = rc.ToString(CultureInfo.InvariantCulture);
        properties["RAM tRRD S"] = (timing3 & 0x1F).ToString(CultureInfo.InvariantCulture);
        properties["RAM tRRD L"] = ((timing3 >> 8) & 0x1F).ToString(CultureInfo.InvariantCulture);
        properties["RAM tRTP"] = ((timing3 >> 24) & 0x1F).ToString(CultureInfo.InvariantCulture);
        properties["RAM tFAW"] = (timing4 & 0x7F).ToString(CultureInfo.InvariantCulture);
        properties["RAM tCWL"] = (timing5 & 0x3F).ToString(CultureInfo.InvariantCulture);
        properties["RAM tWTR S"] = ((timing5 >> 8) & 0x1F).ToString(CultureInfo.InvariantCulture);
        properties["RAM tWTR L"] = ((timing5 >> 16) & 0x7F).ToString(CultureInfo.InvariantCulture);
        properties["RAM tWR"] = (timing6 & 0x7F).ToString(CultureInfo.InvariantCulture);
        properties["RAM command rate"] = ((config >> 10) & 1) == 1 ? "2T" : "1T";
        properties["RAM gear down"] = OnOff(config, 11);
        properties["RAM power down"] = OnOff(ReadUmc(channel, 0x12C), 28);

        // Bank group swap: the address map is left at its reset value when the swap is off.
        properties["RAM BGS"] = ReadUmc(channel, 0x50) == 0x87654321 && ReadUmc(channel, 0x58) == 0x87654321 ? "Off" : "On";
        properties["RAM BGS alt"] = ((ReadUmc(channel, 0xD0) | ReadUmc(channel, 0xD4)) & 0x7F0) != 0 ? "On" : "Off";

        // The delays between two reads, two writes and a change of direction: same chip select, same module, other module.
        uint readRead = ReadUmc(channel, 0x220);
        uint writeWrite = ReadUmc(channel, 0x224);
        uint turnaround = ReadUmc(channel, 0x228);
        if (((readRead >> 24) & 0x3F) is >= 1 and <= 15 && ((writeWrite >> 24) & 0x3F) is >= 1 and <= 15)
        {
            foreach ((string name, uint register) in new[] { ("tRDRD", readRead), ("tWRWR", writeWrite) })
            {
                properties["RAM " + name + " SCL"] = ((register >> 24) & 0x3F).ToString(CultureInfo.InvariantCulture);
                properties["RAM " + name + " SC"] = ((register >> 16) & 0xF).ToString(CultureInfo.InvariantCulture);
                properties["RAM " + name + " SD"] = ((register >> 8) & 0xF).ToString(CultureInfo.InvariantCulture);
                properties["RAM " + name + " DD"] = (register & 0xF).ToString(CultureInfo.InvariantCulture);
            }

            properties["RAM tRDWR"] = ((turnaround >> 8) & 0x1F).ToString(CultureInfo.InvariantCulture);
            properties["RAM tWRRD"] = (turnaround & 0xF).ToString(CultureInfo.InvariantCulture);
            properties["RAM tRDRD ban"] = (readRead >> 30).ToString(CultureInfo.InvariantCulture);
            properties["RAM tWRWR ban"] = (writeWrite >> 30).ToString(CultureInfo.InvariantCulture);
        }

        uint refresh = ReadUmc(channel, 0x230) & 0xFFFF;
        uint modeRegister = ReadUmc(channel, 0x234);
        uint phy = ReadUmc(channel, 0x258);
        if (refresh != 0 && (modeRegister & 0x3F) != 0)
        {
            properties["RAM tREFI"] = refresh.ToString(CultureInfo.InvariantCulture);
            properties["RAM tCKE"] = ((ReadUmc(channel, 0x254) >> 24) & 0x1F).ToString(CultureInfo.InvariantCulture);
            properties["RAM tSTAG"] = ((ReadUmc(channel, 0x250) >> 16) & 0xFF).ToString(CultureInfo.InvariantCulture);
            properties["RAM tMOD"] = ((modeRegister >> 8) & 0x3F).ToString(CultureInfo.InvariantCulture);
            properties["RAM tMODPDA"] = ((modeRegister >> 24) & 0x3F).ToString(CultureInfo.InvariantCulture);
            properties["RAM tMRD"] = (modeRegister & 0x3F).ToString(CultureInfo.InvariantCulture);
            properties["RAM tMRDPDA"] = ((modeRegister >> 16) & 0x3F).ToString(CultureInfo.InvariantCulture);
            properties["RAM tWRMPR"] = ((ReadUmc(channel, 0x28C) >> 24) & 0x3F).ToString(CultureInfo.InvariantCulture);
            properties["RAM tRCPAGE"] = (ReadUmc(channel, 0x21C) >> 20).ToString(CultureInfo.InvariantCulture);
            properties["RAM tPHYWRD"] = ((phy >> 24) & 0x7).ToString(CultureInfo.InvariantCulture);
            properties["RAM tPHYWRL"] = ((phy >> 8) & 0x1F).ToString(CultureInfo.InvariantCulture);
            properties["RAM tPHYRDL"] = ((phy >> 16) & 0x3F).ToString(CultureInfo.InvariantCulture);
        }

        AmdBiosMemory.AddProperties(properties, cl, ras, rp);

        // tRFC has one register per module: 0x260 for chip selects 0 and 1, 0x264 for 2 and 3. Each holds the refresh
        // times of the three refresh modes (1x, 2x and 4x). A chip select is in use when bit 0 of its base address is set.
        bool ChipSelect(uint cs) => (ReadUmc(channel, 4 * cs) & 1) != 0 || (ReadUmc(channel, 0x10 + 4 * cs) & 1) != 0;

        uint rfcRegister = ReadUmc(channel, 0x260);
        if (rfcRegister == 0 || !(ChipSelect(0) || ChipSelect(1)))
            rfcRegister = ChipSelect(2) || ChipSelect(3) ? ReadUmc(channel, 0x264) : 0;

        uint rfc = rfcRegister & 0x7FF;
        if (rfc is > 50 and < 2000)
        {
            properties["RAM tRFC"] = rfc.ToString(CultureInfo.InvariantCulture);
            properties["RAM tRFC2"] = ((rfcRegister >> 11) & 0x7FF).ToString(CultureInfo.InvariantCulture);
            properties["RAM tRFC4"] = (rfcRegister >> 22).ToString(CultureInfo.InvariantCulture);
        }

        uint ReadUmc(uint channelOffset, uint register) => ReadSmnLocked(0x50000 + channelOffset + register);

        static string OnOff(uint register, int bit) => ((register >> bit) & 1) == 1 ? "On" : "Off";
    }

    public override string GetReport()
    {
        StringBuilder r = new();
        r.Append(base.GetReport());
        r.Append(_smu.GetReport());
        return r.ToString();
    }

    /// <inheritdoc />
    public override void Close()
    {
        base.Close();
        _amdFamily17.Close();
        _smu.Close();
    }

    public override void Update()
    {
        base.Update();

        _processor.UpdateSensors();

        foreach (NumaNode node in _processor.Nodes)
        {
            NumaNode.UpdateSensors();

            foreach (Core c in node.Cores)
            {
                c.UpdateSensors();
            }
        }

        _processor.UpdateVirtualSensor();
    }

    private class Processor
    {
        private readonly Sensor _busClock;
        private readonly Sensor _avgClock;
        private readonly Sensor _avgClockEffective;

        private readonly Sensor[] _ccdTemperatures;
        private readonly Sensor _coreTemperatureTctl;
        private readonly Sensor _coreTemperatureTctlTdie;
        private readonly Sensor _coreTemperatureTdie;
        private readonly Sensor _coreVoltage;
        private readonly Amd17Cpu _cpu;
        private readonly Sensor _packagePower;
        private readonly Dictionary<KeyValuePair<uint, RyzenSMU.SmuSensorType>, Sensor> _smuSensors = new();
        private readonly Sensor _socVoltage;

        private Sensor _ccdsAverageTemperature;
        private Sensor _ccdsMaxTemperature;
        private Sensor _coreVids;
        private float[] _pmTable = [];
        private DateTime _lastSampleTime = new(0);
        private uint _lastPwrValue;

        public Processor(Hardware hardware)
        {
            _cpu = (Amd17Cpu)hardware;

            _packagePower = new Sensor("Package", _cpu._sensorTypeIndex[SensorType.Power]++, SensorType.Power, _cpu, _cpu._settings);
            _coreTemperatureTctl = new Sensor("Core (Tctl)", _cpu._sensorTypeIndex[SensorType.Temperature]++, SensorType.Temperature, _cpu, _cpu._settings);
            _coreTemperatureTdie = new Sensor("Core (Tdie)", _cpu._sensorTypeIndex[SensorType.Temperature]++, SensorType.Temperature, _cpu, _cpu._settings);
            _coreTemperatureTctlTdie = new Sensor("Core (Tctl/Tdie)", _cpu._sensorTypeIndex[SensorType.Temperature]++, SensorType.Temperature, _cpu, _cpu._settings);
            _ccdTemperatures = new Sensor[16]; // Turin / Shimada Peak expose up to 16 CCDs (k10temp).
            _coreVoltage = new Sensor("Core (SVI2 TFN)", _cpu._sensorTypeIndex[SensorType.Voltage]++, SensorType.Voltage, _cpu, _cpu._settings);
            _socVoltage = new Sensor("SoC (SVI2 TFN)", _cpu._sensorTypeIndex[SensorType.Voltage]++, SensorType.Voltage, _cpu, _cpu._settings);
            _busClock = new Sensor("Bus Speed", _cpu._sensorTypeIndex[SensorType.Clock]++, SensorType.Clock, _cpu, _cpu._settings);
            _avgClock = new Sensor("Cores (Average)", _cpu._sensorTypeIndex[SensorType.Clock]++, SensorType.Clock, _cpu, _cpu._settings);
            _avgClockEffective = new Sensor("Cores (Average Effective)", _cpu._sensorTypeIndex[SensorType.Clock]++, SensorType.Clock, _cpu, _cpu._settings);

            _cpu.ActivateSensor(_packagePower);
            _cpu.ActivateSensor(_avgClock);
            _cpu.ActivateSensor(_avgClockEffective);

            _coreVids = new Sensor("Core VIDs", _cpu._sensorTypeIndex[SensorType.Voltage]++, SensorType.Voltage, _cpu, _cpu._settings);

            foreach (KeyValuePair<uint, RyzenSMU.SmuSensorType> sensor in _cpu._smu.GetPmTableStructure())
            {
                _smuSensors.Add(sensor, new Sensor(sensor.Value.Name, sensor.Value.Index ?? _cpu._sensorTypeIndex[sensor.Value.Type]++, sensor.Value.Type, _cpu, _cpu._settings));
            }
        }

        public List<NumaNode> Nodes { get; } = new();

        public float[] PmTable => _pmTable;

        public void UpdateSensors()
        {
            NumaNode node = Nodes[0];
            Core core = node?.Cores[0];
            CpuId cpuId = core?.Threads.FirstOrDefault()?.Cpu;

            if (cpuId == null)
                return;

            // MSRC001_0299
            // TU [19:16]
            // ESU [12:8] -> Unit 15.3 micro Joule per increment (default), 1/2^ESU micro Joule
            // PU [3:0]
            bool hasPowerUnit = _cpu._amdFamily17.ReadMsr(MSR_PWR_UNIT, out uint eax, out _, cpuId.Affinity);
            int esu = (int)((eax >> 8) & 0x1F);
            double energyBaseUnit = Math.Pow(0.5, esu);


            // MSRC001_029B
            // total_energy [31:0]
            DateTime sampleTime = DateTime.UtcNow;
            bool hasTotalEnergy = _cpu._amdFamily17.ReadMsr(MSR_PKG_ENERGY_STAT, out eax, out _, cpuId.Affinity);

            uint totalEnergy = eax;

            uint smuSvi0Tfn = 0;
            uint smuSvi0TelPlane0 = 0;
            uint smuSvi0TelPlane1 = 0;

            bool hasSmuSvi0Tfn = false;
            bool hasSmuSvi0TelPlane0 = false;
            bool hasSmuSvi0TelPlane1 = false;

            if (Mutexes.WaitPciBus(10))
            {
                // THM_TCON_CUR_TMP
                // CUR_TEMP [31:21]
                bool hasTemperature = _cpu._amdFamily17.TryReadSmn(F17H_M01H_THM_TCON_CUR_TMP, out uint temperature);

                // SVI0_TFN_PLANE0 [0]
                // SVI0_TFN_PLANE1 [1]
                hasSmuSvi0Tfn = _cpu._amdFamily17.TryReadSmn(F17H_M01H_SVI + 0x8, out smuSvi0Tfn);

                bool supportsPerCcdTemperatures = false;

                // TODO: find a better way because these will probably keep changing in the future.

                uint sviPlane0Offset;
                uint sviPlane1Offset;
                switch (cpuId.Model)
                {
                    case 0x31: // Threadripper 3000.
                        sviPlane0Offset = F17H_M01H_SVI + 0x14;
                        sviPlane1Offset = F17H_M01H_SVI + 0x10;
                        supportsPerCcdTemperatures = true;
                        break;

                    case 0x71: // Zen 2.
                    case 0x21: // Zen 3.
                        sviPlane0Offset = F17H_M01H_SVI + 0x10;
                        sviPlane1Offset = F17H_M01H_SVI + 0xC;
                        supportsPerCcdTemperatures = true;
                        break;

                    case 0x61: //Zen 4
                    case 0x44: //Zen 5
                        sviPlane0Offset = F17H_M01H_SVI + 0x10;
                        sviPlane1Offset = F17H_M01H_SVI + 0xC;
                        supportsPerCcdTemperatures = true;
                        break;

                    default: // Zen and Zen+.
                        sviPlane0Offset = F17H_M01H_SVI + 0xC;
                        sviPlane1Offset = F17H_M01H_SVI + 0x10;
                        break;
                }

                // Zen 5 HEDT/server: family 0x1A models 0x00-0x2F (Turin / Shimada Peak).
                // Threadripper 9970X is model 0x08. Desktop Granite Ridge is 0x40-0x4F (0x44 above).
                bool isZen5Turin = cpuId.Family == 0x1A && cpuId.Model <= 0x2F;
                if (isZen5Turin)
                    supportsPerCcdTemperatures = true;

                // SVI0_PLANE0_VDDCOR [24:16]
                // SVI0_PLANE0_IDDCOR [7:0]
                hasSmuSvi0TelPlane0 = _cpu._amdFamily17.TryReadSmn(sviPlane0Offset, out smuSvi0TelPlane0);

                // SVI0_PLANE1_VDDCOR [24:16]
                // SVI0_PLANE1_IDDCOR [7:0]
                hasSmuSvi0TelPlane1 = _cpu._amdFamily17.TryReadSmn(sviPlane1Offset, out smuSvi0TelPlane1);

                if (hasPowerUnit && hasTotalEnergy)
                {
                    TimeSpan deltaTime = sampleTime - _lastSampleTime;
                    if (_lastSampleTime.Ticks == 0)
                    {
                        deltaTime = new TimeSpan(0);
                        _lastSampleTime = sampleTime;
                        _lastPwrValue = totalEnergy;
                    }

                    _lastSampleTime = sampleTime;

                    // ticks diff
                    // power consumption
                    // power.Value = (float) ((double)pu * 0.125);
                    // energyBaseUnit = micro Joule per increment, from [ESU]

                    long pwr;
                    if (_lastPwrValue <= totalEnergy)
                        pwr = totalEnergy - _lastPwrValue;
                    else
                        pwr = (0xffffffff - _lastPwrValue) + totalEnergy;

                    // update for next sample
                    _lastPwrValue = totalEnergy;

                    if (deltaTime.Ticks > 0)
                    {
                        double energy = energyBaseUnit * pwr;
                        energy /= deltaTime.TotalSeconds;

                        if (!double.IsNaN(energy))
                            _packagePower.Value = (float)energy;
                    }
                }

                if (hasTemperature)
                {
                    // current temp Bit [31:21]
                    // Newer Zen parts can signal the 49 C adjustment through TJ_SEL[17:16] as well as RANGE_SEL[19].
                    bool tempOffsetFlag = (temperature & F17H_TEMP_RANGE_SEL_MASK) != 0 || (temperature & F17H_TEMP_TJ_SEL_MASK) == F17H_TEMP_TJ_SEL_MASK;
                    temperature = (temperature >> 21) * 125;

                    float offset = 0.0f;

                    // Offset table: https://github.com/torvalds/linux/blob/master/drivers/hwmon/k10temp.c#L78
                    if (string.IsNullOrWhiteSpace(cpuId.Name))
                        offset = 0;
                    else if (cpuId.Name.Contains("1600X") || cpuId.Name.Contains("1700X") || cpuId.Name.Contains("1800X"))
                        offset = -20.0f;
                    else if (cpuId.Name.Contains("Threadripper 19") || cpuId.Name.Contains("Threadripper 29"))
                        offset = -27.0f;
                    else if (cpuId.Name.Contains("2700X"))
                        offset = -10.0f;

                    float t = temperature * 0.001f;
                    if (tempOffsetFlag)
                        t += -49.0f;

                    if (offset < 0)
                    {
                        _coreTemperatureTctl.Value = t;
                        _coreTemperatureTdie.Value = t + offset;

                        _cpu.ActivateSensor(_coreTemperatureTctl);
                        _cpu.ActivateSensor(_coreTemperatureTdie);
                    }
                    else
                    {
                        // Zen 2 doesn't have an offset so Tdie and Tctl are the same.
                        _coreTemperatureTctlTdie.Value = t;
                        _cpu.ActivateSensor(_coreTemperatureTctlTdie);
                    }
                }

                // Tested only on R5 3600 & Threadripper 3960X, 5900X, 7900X.
                // Zen 5 Turin CCD map: linux/drivers/hwmon/k10temp.c (offset 0x1F0 from 0x59800).
                if (supportsPerCcdTemperatures)
                {
                    uint ccdBase;
                    uint ccdCount;
                    if (isZen5Turin)
                    {
                        ccdBase = F1AH_M00H_CCD1_TEMP;
                        ccdCount = 16;
                    }
                    else if (cpuId.Model is 0x61 or 0x44) // Raphael or GraniteRidge
                    {
                        ccdBase = F17H_M61H_CCD1_TEMP;
                        ccdCount = 8;
                    }
                    else
                    {
                        ccdBase = F17H_M70H_CCD1_TEMP;
                        ccdCount = 8;
                    }

                    for (uint i = 0; i < ccdCount; i++)
                    {
                        if (!_cpu._amdFamily17.TryReadSmn(ccdBase + i * 0x4, out uint ccdRawTemp))
                            continue;

                        bool ccdPresent = isZen5Turin
                            ? (ccdRawTemp & F17H_CCD_TEMP_VALID) != 0
                            : (ccdRawTemp & 0xFFF) > 0;
                        ccdRawTemp &= 0xFFF;
                        float ccdTemp = ((ccdRawTemp * 125) - 305000) * 0.001f;
                        if (ccdPresent && ccdTemp < 125) // Zen 2 reports 95 degrees C max, but it might exceed that.
                        {
                            if (_ccdTemperatures[i] == null)
                            {
                                _cpu.ActivateSensor(_ccdTemperatures[i] = new Sensor($"CCD{i + 1} (Tdie)",
                                                                                     _cpu._sensorTypeIndex[SensorType.Temperature]++,
                                                                                     SensorType.Temperature,
                                                                                     _cpu,
                                                                                     _cpu._settings));
                            }

                            _ccdTemperatures[i].Value = ccdTemp;
                        }
                    }

                    Sensor[] activeCcds = _ccdTemperatures.Where(x => x != null).ToArray();
                    if (activeCcds.Length > 1)
                    {
                        // No need to get the max / average ccds temp if there is only one CCD.

                        if (_ccdsMaxTemperature == null)
                        {
                            _cpu.ActivateSensor(_ccdsMaxTemperature = new Sensor("CCDs Max (Tdie)",
                                                                                 _cpu._sensorTypeIndex[SensorType.Temperature]++,
                                                                                 SensorType.Temperature,
                                                                                 _cpu,
                                                                                 _cpu._settings));
                        }

                        if (_ccdsAverageTemperature == null)
                        {
                            _cpu.ActivateSensor(_ccdsAverageTemperature = new Sensor("CCDs Average (Tdie)",
                                                                                     _cpu._sensorTypeIndex[SensorType.Temperature]++,
                                                                                     SensorType.Temperature,
                                                                                     _cpu,
                                                                                     _cpu._settings));
                        }

                        _ccdsMaxTemperature.Value = activeCcds.Max(x => x.Value);
                        _ccdsAverageTemperature.Value = activeCcds.Average(x => x.Value);
                    }
                }

                Mutexes.ReleasePciBus();
            }

            // voltage
            const double vidStep = 0.00625;
            double vcc;
            uint svi0PlaneXVddCor;

            if (cpuId.Model is 0x61 or 0x44) // Readout not working for Ryzen 7000/9000.
                smuSvi0Tfn |= 0x01 | 0x02;

            // Core (0x01).
            if (hasSmuSvi0Tfn && hasSmuSvi0TelPlane0 && (smuSvi0Tfn & 0x01) == 0)
            {
                svi0PlaneXVddCor = (smuSvi0TelPlane0 >> 16) & 0xff;
                vcc = 1.550 - (vidStep * svi0PlaneXVddCor);
                _coreVoltage.Value = (float)vcc;

                _cpu.ActivateSensor(_coreVoltage);
            }

            // SoC (0x02), not every Zen cpu has this voltage.
            if (hasSmuSvi0Tfn && hasSmuSvi0TelPlane1 &&
                (cpuId.Model is 0x11 or 0x21 or 0x71 or 0x31 || (smuSvi0Tfn & 0x02) == 0))
            {
                svi0PlaneXVddCor = (smuSvi0TelPlane1 >> 16) & 0xff;
                vcc = 1.550 - (vidStep * svi0PlaneXVddCor);
                _socVoltage.Value = (float)vcc;

                _cpu.ActivateSensor(_socVoltage);
            }

            double timeStampCounterMultiplier = GetTimeStampCounterMultiplier(cpuId.Affinity);
            if (timeStampCounterMultiplier > 0)
            {
                _busClock.Value = (float)(_cpu.TimeStampCounterFrequency / timeStampCounterMultiplier);
                _cpu.ActivateSensor(_busClock);
            }

            _pmTable = _cpu._smu.IsPmTableLayoutDefined() ? _cpu._smu.GetPmTable() : [];

            foreach (KeyValuePair<KeyValuePair<uint, RyzenSMU.SmuSensorType>, Sensor> sensor in _smuSensors)
            {
                if (_pmTable.Length > sensor.Key.Key)
                {
                    sensor.Value.Value = _pmTable[sensor.Key.Key] * sensor.Key.Value.Scale;
                    if (sensor.Value.Value != 0)
                        _cpu.ActivateSensor(sensor.Value);
                }
            }
        }

        public void UpdateVirtualSensor()
        {
            if (Nodes == null || Nodes.Count == 0)
                return;

            // Core clocks need two counter samples. Do not record the initial
            // placeholder zeros, or a partial average, in Min/Max and history.
            if (Nodes.All(node => node.Cores.Count > 0 && node.Cores.All(core => core.HasCoreClock)))
                _avgClock.Value = (float)Math.Round(Nodes.Average(x => x.CoreClock), 0);
            else
                _avgClock.Value = null;

            if (Nodes.All(node => node.Cores.Count > 0 && node.Cores.All(core => core.HasEffectiveClock)))
                _avgClockEffective.Value = (float)Math.Round(Nodes.Average(x => x.EffectiveClock), 0);
            else
                _avgClockEffective.Value = null;

            double voltage = Nodes.Average(x => x.CoreVoltage);
            if (voltage > 0)
            {
                _coreVids.Value = (float)Math.Round(voltage, 4);
                _cpu.ActivateSensor(_coreVids);
            }
            else
            {
                _coreVids.Value = null;
            }
        }

        private double GetTimeStampCounterMultiplier(GroupAffinity affinity)
        {
            if (!_cpu._amdFamily17.ReadMsr(MSR_PSTATE_0, out uint eax, out _, affinity))
                return 0;

            if (_cpu._family == 0x1a)
            {
                //zen 5
                uint cpuFid = eax & 0xfff;
                return (cpuFid * 5) / 100.0;
            }
            else
            {
                uint cpuDfsId = (eax >> 8) & 0x3f;
                uint cpuFid = eax & 0xff;
                return cpuDfsId == 0 ? 0 : 2.0 * cpuFid / cpuDfsId;
            }
        }

        public sealed class PerCoreBaseIndices
        {
            public int Frequency { get; set; }
            public int Voltage { get; set; }
            public int Temperature { get; set; }
            public int Power { get; set; }
        }

        public static PerCoreBaseIndices GetPerCoreBaseIndices(uint pmTableVersion)
        {
            return pmTableVersion switch
            {
                0x00620205 or 0x00621202 => new PerCoreBaseIndices { Frequency = 349, Voltage = 317, Temperature = 333, Power = 301 },

                // Zen 3 with one CCD. The voltage block holds an average that drops while a core sleeps, not a VID, so it is left out.
                0x00380905 => new PerCoreBaseIndices { Frequency = 212, Voltage = -1, Temperature = 188, Power = 172 },
                _ => null,
            };
        }

        public void AppendThread(CpuId thread, int numaId, int coreId)
        {
            NumaNode node = null;
            foreach (NumaNode n in Nodes)
            {
                if (n.NodeId == numaId)
                {
                    node = n;
                    break;
                }
            }

            if (node == null)
            {
                node = new NumaNode(_cpu, numaId);
                Nodes.Add(node);
            }

            if (thread != null)
                node.AppendThread(thread, coreId);
        }
    }

    private class NumaNode
    {
        private readonly Amd17Cpu _cpu;

        public NumaNode(Amd17Cpu cpu, int id)
        {
            Cores = new List<Core>();
            NodeId = id;
            _cpu = cpu;
        }

        public List<Core> Cores { get; }

        public int NodeId { get; }

        public double CoreClock
        {
            get
            {
                if (Cores == null)
                    return 0;

                return Cores.Average(x => x.CoreClock);
            }
        }

        public double EffectiveClock
        {
            get
            {
                if (Cores == null)
                    return 0;

                return Cores.Average(x => x.EffectiveClock);
            }
        }

        public double CoreVoltage
        {
            get
            {
                if (Cores == null)
                    return 0;

                return Cores.Average(x => x.CoreVoltage);
            }
        }

        public void AppendThread(CpuId thread, int coreId)
        {
            Core core = null;
            foreach (Core c in Cores)
            {
                if (c.CoreId == coreId)
                    core = c;
            }

            if (core == null)
            {
                core = new Core(_cpu, coreId);
                Cores.Add(core);
            }

            if (thread != null)
                core.AppendThread(thread);
        }

        public static void UpdateSensors()
        { }
    }

    private class CpuThread
    {
        private DateTime _sampleTime = new(0);
        private DateTime _lastSampleTime = new(0);
        private ulong _mperf = 0;
        private ulong _aperf = 0;
        private ulong _mperfLast = 0;
        private ulong _aperfLast = 0;
        private ulong _mperfDelta = 0;
        private ulong _aperfDelta = 0;

        private CpuId _cpuId;
        private Amd17Cpu _cpu;
        public CpuId Cpu { get { return _cpuId; } }

        public TimeSpan SampleDuration { get; private set; } = TimeSpan.Zero;
        public double EffectiveClock { get; private set; } = 0;

        public ulong MperfDelta { get { return _mperfDelta; } }
        public ulong AperfDelta { get { return _aperfDelta; } }

        public CpuThread(Amd17Cpu cpu, CpuId cpuId)
        {
            _cpu = cpu;
            _cpuId = cpuId;
        }

        public void ReadPerformanceCounter()
        {
            ThreadAffinity.Set(Cpu.Affinity);

            _sampleTime = DateTime.UtcNow;

            // performance counter
            // MSRC000_00E7, P0 state counter
            _cpu._amdFamily17.ReadMsr(MSR_MPERF_RO, out ulong edxeax, Cpu.Affinity);
            _mperf = edxeax;

            // MSRC000_00E8, C0 state counter
            _cpu._amdFamily17.ReadMsr(MSR_APERF_RO, out edxeax, Cpu.Affinity);
            _aperf = edxeax;
        }

        public void UpdateMeasurements()
        {
            if (_mperf < _mperfLast || _aperf < _aperfLast)
            {
                // current measurment is invalid when _mperf or _aperf overflow
                _lastSampleTime = new(0);
            }

            if (_lastSampleTime.Ticks == 0)
            {
                _lastSampleTime = _sampleTime;
                _mperfLast = _mperf;
                _aperfLast = _aperf;

                _mperfDelta = 0;
                _aperfDelta = 0;
                return;
            }

            SampleDuration = _sampleTime - _lastSampleTime;
            _lastSampleTime = _sampleTime;

            _mperfDelta = _mperf - _mperfLast;
            _aperfDelta = _aperf - _aperfLast;
            _mperfLast = _mperf;
            _aperfLast = _aperf;

            if (_mperfDelta > 20000e6)
                _mperfDelta = 0;
            if (_aperfDelta > 20000e6)
                _aperfDelta = 0;

            if (_aperfDelta == 0 || _mperfDelta == 0)
            {
                //overflow possible, numbers are > 20 GHz
                _lastSampleTime = new(0);
                return;
            }

            //effective clock
            double freq = (double)_aperfDelta / (SampleDuration.TotalMilliseconds * 1000.0);
            EffectiveClock = Math.Round(freq);
        }

        public bool HasValidCounters()
        {
            return _mperfDelta > 0 && _aperfDelta > 0 && SampleDuration.Ticks > 0;
        }
    }

    private class Core
    {
        private readonly Sensor _clock;
        private readonly Sensor _clockEffective;
        private readonly Amd17Cpu _cpu;
        private readonly Sensor _multiplier;
        private readonly Sensor _power;
        private readonly Sensor _temperature;
        private readonly Sensor _vcore;
        private ISensor _busSpeed;
        private DateTime _lastSampleTime = new(0);
        private uint _lastPwrValue = 0;
        private float? _pmTableVoltage;

        public double CoreClock => _clock.Value.GetValueOrDefault();
        public bool HasCoreClock => _clock.Value.HasValue;
        public bool HasEffectiveClock => _clockEffective.Value.HasValue;
        public double EffectiveClock { get; set; } = 0;
        public double CoreVoltage => _pmTableVoltage.GetValueOrDefault();

        public Core(Amd17Cpu cpu, int id)
        {
            _cpu = cpu;
            CoreId = id;
            _clock = new Sensor("Core #" + CoreId, _cpu._sensorTypeIndex[SensorType.Clock]++, SensorType.Clock, cpu, cpu._settings);
            _clockEffective = new Sensor("Core #" + CoreId + " (Effective)", _cpu._sensorTypeIndex[SensorType.Clock]++, SensorType.Clock, cpu, cpu._settings);
            _multiplier = new Sensor("Core #" + CoreId, cpu._sensorTypeIndex[SensorType.Factor]++, SensorType.Factor, cpu, cpu._settings);
            _power = new Sensor("Core #" + CoreId + " (SMU)", cpu._sensorTypeIndex[SensorType.Power]++, SensorType.Power, cpu, cpu._settings);
            _vcore = new Sensor("Core #" + CoreId + " VID", cpu._sensorTypeIndex[SensorType.Voltage]++, SensorType.Voltage, cpu, cpu._settings);
            _temperature = new Sensor("Core #" + CoreId, cpu._sensorTypeIndex[SensorType.Temperature]++, SensorType.Temperature, cpu, cpu._settings);

            cpu.ActivateSensor(_clock);
            cpu.ActivateSensor(_clockEffective);
            cpu.ActivateSensor(_multiplier);
            cpu.ActivateSensor(_power);
        }

        public int CoreId { get; }

        public List<CpuThread> Threads { get; } = new List<CpuThread>();

        public void AppendThread(CpuId cpuId)
        {
            CpuThread t = new CpuThread(_cpu, cpuId);
            Threads.Add(t);
        }

        /// <summary>
        /// Reads the P0 frequency in MHz from the P-state definition, or 0 if it cannot be read.
        /// </summary>
        private double GetP0Clock(uint family)
        {
            if (!_cpu._amdFamily17.ReadMsr(MSR_PSTATE_0, out uint eax, out _, Threads[0].Cpu.Affinity) || eax == 0)
                return 0;

            if (family == 0x1A)
                return (eax & 0xfff) * 5.0;

            uint cpuDfsId = (eax >> 8) & 0x3f;
            uint cpuFid = eax & 0xff;
            return cpuDfsId > 0 ? cpuFid / (double)cpuDfsId * 200.0 : 0;
        }

        public void UpdateSensors()
        {
            if (Threads.Count == 0)
                return;

            CpuThread thread = Threads[0];
            GroupAffinity previousAffinity = ThreadAffinity.Set(thread.Cpu.Affinity);

            // MSRC001_0299
            // TU [19:16]
            // ESU [12:8] -> Unit 15.3 micro Joule per increment (default), 1/2^ESU micro Joule
            // PU [3:0]
            _cpu._amdFamily17.ReadMsr(MSR_PWR_UNIT, out uint eax, out uint _, thread.Cpu.Affinity);
            int esu = (int)((eax >> 8) & 0x1F);
            double energyBaseUnit = Math.Pow(0.5, esu);

            // MSRC001_029A
            // total_energy [31:0]
            DateTime sampleTime = DateTime.UtcNow;
            _cpu._amdFamily17.ReadMsr(MSR_CORE_ENERGY_STAT, out eax, out _, thread.Cpu.Affinity);
            uint totalEnergy = eax;

            // MSRC001_0293
            // CurHwPstate [24:22]
            // CurCpuVid [21:14]
            // CurCpuDfsId [13:8]
            // CurCpuFid [7:0] zen1..4
            // CurCpuFid [11:0] zen5
            bool hasPstateStatus = _cpu._amdFamily17.ReadMsr(MSR_HARDWARE_PSTATE_STATUS, out uint msrPstate, out _, thread.Cpu.Affinity);
            int curCpuVid = (int)((msrPstate >> 14) & 0xff);

            foreach (var t in Threads)
            {
                t.ReadPerformanceCounter();
            }

            // MSRC001_0063[P - state Status](PStateStat)
            // Ring0.ReadMsr(MSR_PSTATE_STATUS, out eax, out _);
            // int curPstateStaus = (int)(eax & 0x7);

            // MSRC001_0064 + x
            // PstateEn[63], 1 == enabled
            // IddDiv [31:30]
            // IddValue [29:22]
            // CpuVid [21:14]
            // CpuDfsId [13:8]
            // CpuFid [7:0] zen1..4
            // CpuFid [11:0] zen5
            // Ring0.ReadMsr(MSR_PSTATE_0 + curPstateStaus, out eax, out uint edx);
            // uint curPstate = eax;
            // int PstateEn = (int)(edx >> 31);

            ThreadAffinity.Set(previousAffinity);

            // Update clock counter and cffective clock calculation
            Threads.ForEach(t => t.UpdateMeasurements());
            EffectiveClock = Threads.Average(x => x.EffectiveClock);

            // The first update has no earlier counter sample, so the clock is unknown rather than 0.
            _clockEffective.Value = Threads.All(t => t.SampleDuration.Ticks > 0) ? (float)EffectiveClock : null;

            bool isZen5 = thread.Cpu.Family == 0x1a;

            // A P-state status of 0 is handled below with the P0 clock, so only a failed read leaves the clock unknown.
            if (!hasPstateStatus)
            {
                _clock.Value = null;
                _multiplier.Value = null;
            }
            else if (thread.HasValidCounters())
            {
                double coreClock = 0;
                double busClock = 100.0; //bus speed in MHz
                _busSpeed ??= _cpu.Sensors.FirstOrDefault(x => x.Name == "Bus Speed");
                if (_busSpeed?.Value.HasValue == true && _busSpeed.Value > 0)
                    busClock = (double)_busSpeed.Value;

                if (isZen5)
                {
                    // zen5 (0x1A)
                    // 57896-B0-PUB_3.00.pdf, CoreCOF
                    // CoreCOF is Core current operating frequency in MHz.CoreCOF = Core::X86::Msr::PStateDef[CpuFid[11:0]] * 5MHz
                    // CpuFid[11:0]: core frequency ID.Read - write.Reset: XXXh.Specifies the core frequency multiplier.The core
                    // COF is a function of CpuFid and CpuDid, and defined by CoreCOF.
                    int curCpuFid = (int)(msrPstate & 0xfff);
                    coreClock = curCpuFid * 5;

                    // multiplier, clock speed with 100Mhz as Multiplier Reference
                    _multiplier.Value = curCpuFid > 0 ? (float)((curCpuFid * 5) / busClock) : null;
                }
                else
                {
                    // clock zen 0x17 and 0x19
                    // 55570-B1-3.16_PUB_NRV.pdf, CoreCOF
                    // CoreCOF is (Core::X86::Msr::PStateDef[CpuFid[7:0]] / Core::X86::Msr::PStateDef[CpuDfsId]) * 200
                    // CpuFid[7:0]: core frequency ID.Read - write.Reset: XXh.Specifies the core frequency multiplier.The core
                    // COF is a function of CpuFid and CpuDid, and defined by CoreCOF.
                    int curCpuDfsId = (int)((msrPstate >> 8) & 0x3f);
                    int curCpuFid = (int)(msrPstate & 0xff);

                    // A divisor of 0 means the MSR could not be read, for example without administrator rights.
                    coreClock = curCpuDfsId > 0 ? curCpuFid / (double)curCpuDfsId * (busClock * 2) : 0;

                    // multiplier
                    _multiplier.Value = curCpuDfsId > 0 ? (float)(curCpuFid / (double)curCpuDfsId * 2.0) : null;
                }

                if (coreClock > 0)
                {
                    //clock values valid when AperfDelta < MperfDelta (ratio is < 1.0)
                    if (thread.AperfDelta < thread.MperfDelta)
                        coreClock = ((double)thread.AperfDelta / (double)thread.MperfDelta) * coreClock;
                }
                else
                {
                    // The current P-state reads 0 on some systems. MPERF counts at the P0 frequency, so P0 scaled by
                    // APERF / MPERF gives the clock while the core is active.
                    double p0Clock = GetP0Clock(thread.Cpu.Family);
                    if (p0Clock > 0)
                    {
                        coreClock = p0Clock * thread.AperfDelta / thread.MperfDelta;
                        _multiplier.Value = (float)(coreClock / busClock);
                    }
                }

                double roundedClock = Math.Round(coreClock);
                _clock.Value = roundedClock > 0 ? (float)roundedClock : null;
            }

            // Vcore voltage, unknown if the P-state status could not be read.
            // Zen 4 and Zen 5 encode the VID for SVI3: 0.245 V plus 5 mV per step. Older Zen use SVI2: 1.55 V minus 6.25 mV per step.
            bool isSvi3 = _cpu._family == 0x1A || _cpu._family == 0x19 && _cpu._model >= 0x60;
            double vcc = isSvi3 ? 0.245 + (0.005 * curCpuVid) : 1.550 - (0.00625 * curCpuVid);
            _vcore.Value = msrPstate != 0 ? (float)vcc : null;

            // core power consumption
            //current delta time
            TimeSpan deltaTime = sampleTime - _lastSampleTime;
            if (_lastSampleTime.Ticks == 0)
            {
                deltaTime = new(0);
                _lastSampleTime = sampleTime;
                _lastPwrValue = totalEnergy;
            }
            _lastSampleTime = sampleTime;

            if (deltaTime.Ticks > 0)
            {
                // power.Value = (float) ((double)pu * 0.125);
                // energyBaseUnit = micro Joule per increment, from [ESU]
                // ticks diff
                long pwr;
                if (_lastPwrValue <= totalEnergy)
                    pwr = totalEnergy - _lastPwrValue;
                else
                    pwr = (0xffffffff - _lastPwrValue) + totalEnergy;

                // update for next sample
                _lastPwrValue = totalEnergy;

                double energy = energyBaseUnit * pwr;
                energy /= deltaTime.TotalSeconds;

                if (!double.IsNaN(energy))
                    _power.Value = (float)energy;
            }

            UpdatePmTableSensors();

            if (_pmTableVoltage.HasValue)
            {
                _vcore.Value = _pmTableVoltage;
            }

            // Some systems read the P-state status as 0 and have no PM table voltage, so the VID stays hidden until known.
            if (_vcore.Value.HasValue)
                _cpu.ActivateSensor(_vcore);
        }

        private void UpdatePmTableSensors()
        {
            _pmTableVoltage = null;

            Processor.PerCoreBaseIndices indices = Processor.GetPerCoreBaseIndices(_cpu._smu.PmTableVersion);
            if (indices is null)
            {
                return;
            }

            // The blocks of this table have a slot per core position of the die. Only with all eight cores present is
            // the n-th core known to sit in the n-th slot; with fewer, a value could belong to a neighbor.
            if (_cpu._smu.PmTableVersion == 0x00380905 && _cpu._coreCount != 8)
            {
                return;
            }

            float[] pmTable = _cpu._processor.PmTable;
            if (pmTable.Length == 0)
            {
                return;
            }

            int coreIndex = CoreId - 1;

            int voltageIndex = indices.Voltage + coreIndex;
            if (indices.Voltage >= 0 && (uint)voltageIndex < (uint)pmTable.Length && pmTable[voltageIndex] is > 0.1f and < 3.0f)
            {
                _pmTableVoltage = pmTable[voltageIndex];
            }

            int temperatureIndex = indices.Temperature + coreIndex;
            if ((uint)temperatureIndex < (uint)pmTable.Length)
            {
                float temperature = pmTable[temperatureIndex];
                if (temperature is > 0 and < 125)
                {
                    _temperature.Value = temperature;
                    _cpu.ActivateSensor(_temperature);
                }
            }
        }
    }

    // ReSharper disable InconsistentNaming
    private const uint COFVID_STATUS = 0xC0010071;
    private const uint F17H_M01H_SVI = 0x0005A000;
    private const uint F17H_M01H_THM_TCON_CUR_TMP = 0x00059800;
    private const uint F17H_M70H_CCD1_TEMP = 0x00059954;
    private const uint F17H_M61H_CCD1_TEMP = 0x00059b08;
    private const uint F1AH_M00H_CCD1_TEMP = 0x000599F0; // 0x59800 + 0x1F0 (k10temp Turin / Shimada Peak)
    private const uint F17H_CCD_TEMP_VALID = 0x800;
    private const uint F17H_TEMP_RANGE_SEL_MASK = 0x80000;
    private const uint F17H_TEMP_TJ_SEL_MASK = 0x30000;
    private const uint FAMILY_17H_PCI_CONTROL_REGISTER = 0x60;
    private const uint HWCR = 0xC0010015;
    private const uint MSR_CORE_ENERGY_STAT = 0xC001029A;
    private const uint MSR_HARDWARE_PSTATE_STATUS = 0xC0010293;
    private const uint MSR_PKG_ENERGY_STAT = 0xC001029B;
    private const uint MSR_PSTATE_STATUS = 0xC0010063;
    private const uint MSR_PSTATE_0 = 0xC0010064;
    private const uint MSR_PWR_UNIT = 0xC0010299;
    private const uint MSR_MPERF_RO = 0xC000_00E7;
    private const uint MSR_APERF_RO = 0xC000_00E8;
    private const uint PERF_CTL_0 = 0xC0010000;
    private const uint PERF_CTR_0 = 0xC0010004;
    // ReSharper restore InconsistentNaming
}
