// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// Partial Copyright (C) Michael Möller <mmoeller@openhardwaremonitor.org> and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using LibreHardwareMonitor.Hardware.Memory.Sensors;
using RAMSPDToolkit.SPD;
using RAMSPDToolkit.SPD.Interfaces;
using RAMSPDToolkit.SPD.Interop.Shared;

namespace LibreHardwareMonitor.Hardware.Memory;

internal sealed class DimmMemory : Hardware
{
    private readonly SortedDictionary<string, string> _properties = new();
    private readonly SpdThermalSensor _thermalSensor;

    public DimmMemory(SPDAccessor accessor, string name, Identifier identifier, ISettings settings)
        : base(name, identifier, settings)
    {
        // Read once, because reading the SPD can change its page.
        ReadProperties(accessor);

        //Only add thermal sensor if present
        if (accessor is IThermalSensor ts && ts.HasThermalSensor)
        {
            //Check which kind of RAM we have
            switch (accessor.MemoryType())
            {
                case SPDMemoryType.SPD_DDR4_SDRAM:
                case SPDMemoryType.SPD_DDR4E_SDRAM:
                case SPDMemoryType.SPD_LPDDR4_SDRAM:
                case SPDMemoryType.SPD_LPDDR4X_SDRAM:
                case SPDMemoryType.SPD_DDR5_SDRAM:
                case SPDMemoryType.SPD_LPDDR5_SDRAM:
                    _thermalSensor = new SpdThermalSensor($"DIMM #{accessor.Index}",
                                                          0,
                                                          SensorType.Temperature,
                                                          this,
                                                          settings,
                                                          accessor as IThermalSensor);
                    break;
            }
        }

        bool hasThermalSensor = _thermalSensor != null;

        //Add thermal sensor
        if (hasThermalSensor)
            ActivateSensor(_thermalSensor);

        //Add other sensors
        CreateSensors(accessor, hasThermalSensor);
    }

    public override HardwareType HardwareType => HardwareType.Memory;

    public override IDictionary<string, string> Properties => new SortedDictionary<string, string>(_properties);

    private void ReadProperties(SPDAccessor accessor)
    {
        try
        {
            AddProperty("Memory type", accessor.MemoryType().ToString().Replace("SPD_", string.Empty).Replace("_", " "));
            AddProperty("Module manufacturer", accessor.GetModuleManufacturerString());
            AddProperty("DRAM manufacturer", accessor.GetDRAMManufacturerString());
            AddProperty("Part number", accessor.ModulePartNumber()?.Trim());

            float capacity = accessor.GetCapacity();
            if (capacity > 0)
                AddProperty("Capacity", capacity.ToString("0.##", CultureInfo.InvariantCulture) + " GB");

            AddProperty("Manufacturing date", accessor.ModuleManufacturingDate()?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            if (accessor is DDR4Accessor ddr4)
                ReadPropertiesDDR4(ddr4);
        }
        catch (Exception)
        {
            // The properties are optional.
        }
    }

    private void AddProperty(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            _properties[name] = value;
    }

    /// <summary>
    /// Reads how a DDR4 module is built and the speeds it is rated for: the standard one and the XMP profiles.
    /// </summary>
    private void ReadPropertiesDDR4(DDR4Accessor accessor)
    {
        // The library uses the same accessor for LPDDR4, whose bytes mean other things. The type byte is read again
        // here, because a read that fails returns zero and would otherwise be shown as a module with one rank.
        if (accessor.At(2) is not (0x0C or 0x0E))
            return;

        AddProperty("Module type", (accessor.At(3) & 0x0F) switch
        {
            1 => "RDIMM",
            2 => "UDIMM",
            3 => "SO-DIMM",
            4 => "LRDIMM",
            5 => "Mini-RDIMM",
            6 => "Mini-UDIMM",
            _ => null
        });

        // Each read takes a few milliseconds, so no byte is read twice.
        byte organization = accessor.At(12);
        AddProperty("Ranks", (((organization >> 3) & 0x07) + 1).ToString(CultureInfo.InvariantCulture));

        if ((organization & 0x07) <= 3)
            AddProperty("Chip width", "x" + (4 << (organization & 0x07)).ToString(CultureInfo.InvariantCulture));

        AddProperty("Chip density", (accessor.At(4) & 0x0F) switch
        {
            2 => "1 Gbit",
            3 => "2 Gbit",
            4 => "4 Gbit",
            5 => "8 Gbit",
            6 => "16 Gbit",
            7 => "32 Gbit",
            8 => "12 Gbit",
            9 => "24 Gbit",
            _ => null
        });

        var timings = accessor.SDRAMTimings;
        AddProperty("JEDEC profile",
                    FormatProfile((double)timings.MinimumCycleTime,
                                  (double)timings.MinimumCASLatencyTime,
                                  (double)timings.MinimumRASToCASDelayTime,
                                  (double)timings.MinimumRowPrechargeDelayTime,
                                  (double)timings.MinimumActiveToPrechargeDelayTime,
                                  1.2));

        // XMP 2.0: a header at byte 384 and up to two profiles of 47 bytes from byte 393. Times are multiples of
        // 0.125 ns with a signed correction in picoseconds.
        if (accessor.At(384) != 0x0C || accessor.At(385) != 0x4A)
            return;

        byte enabled = accessor.At(386);

        for (int profile = 0; profile < 2; profile++)
        {
            if (((enabled >> profile) & 1) == 0)
                continue;

            ushort start = (ushort)(393 + (profile * 47));
            double Time(int coarse, int fine) => (accessor.At((ushort)(start + coarse)) * 0.125) + ((sbyte)accessor.At((ushort)(start + fine)) * 0.001);

            byte voltage = accessor.At(start);
            AddProperty("XMP profile " + (profile + 1).ToString(CultureInfo.InvariantCulture),
                        FormatProfile(Time(3, 38),
                                      Time(8, 37),
                                      Time(9, 36),
                                      Time(10, 35),
                                      (((accessor.At((ushort)(start + 11)) & 0x0F) << 8) | accessor.At((ushort)(start + 12))) * 0.125,
                                      (voltage >> 7) + ((voltage & 0x7F) / 100.0)));
        }
    }

    /// <summary>
    /// Formats a speed rating such as "DDR4-3200 16-18-18-36 1.35 V" from times in nanoseconds.
    /// </summary>
    /// <returns>The rating, or null if the times cannot be a DDR4 rating.</returns>
    private static string FormatProfile(double cycle, double cas, double rcd, double rp, double ras, double voltage)
    {
        if (cycle is < 0.3 or > 2)
            return null;

        // A time is rounded up to whole clock cycles. The standard allows 0.026 cycles for the rounding of the stored
        // times, or a cycle time stored as 0.555 ns for DDR4-3600 would turn CL18 into CL19.
        int Cycles(double time) => (int)Math.Ceiling((time / cycle) - 0.026);

        if (Cycles(cas) is < 5 or > 40 || voltage is < 1 or > 2)
            return null;

        // Speeds are multiples of 33.3 MHz; the cycle time is stored rounded.
        double speed = Math.Round(2000 / cycle / (100 / 3.0)) * (100 / 3.0);

        return string.Format(CultureInfo.InvariantCulture, "DDR4-{0:0} {1}-{2}-{3}-{4} {5:0.0##} V", Math.Floor(speed), Cycles(cas), Cycles(rcd), Cycles(rp), Cycles(ras), voltage);
    }

    public override void Update()
    {
        _thermalSensor?.UpdateSensor();
    }

    private void CreateSensors(SPDAccessor accessor, bool hasThermalSensor)
    {
        if (accessor is DDR4Accessor ddr4)
        {
            CreateSensorsDDR4(ddr4, hasThermalSensor);
        }
        else if (accessor is DDR5Accessor ddr5)
        {
            CreateSensorsDDR5(ddr5, hasThermalSensor);
        }
    }

    private void CreateSensorsDDR4(DDR4Accessor accessor, bool hasThermalSensor)
    {
        if (hasThermalSensor)
        {
            //Temperature Resolution (fixed value)
            AddSensor("Temperature Sensor Resolution", 1, false, SensorType.Temperature, accessor.TemperatureResolution);
            AddSensor("Thermal Sensor Low Limit", 2, false, SensorType.Temperature, accessor.ThermalSensorLowLimit);
            AddSensor("Thermal Sensor High Limit", 3, false, SensorType.Temperature, accessor.ThermalSensorHighLimit);
            AddSensor("Thermal Sensor Critical Limit", 4, false, SensorType.Temperature, accessor.ThermalSensorCriticalLimit);
        }

        //Timings
        AddSensor("tCKAVGmin (Minimum Cycle Time)", 20, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumCycleTime);
        AddSensor("tCKAVGmax (Maximum Cycle Time)", 21, false, SensorType.Timing, (float)accessor.SDRAMTimings.MaximumCycleTime);
        AddSensor("tAA (CAS Latency Time)", 22, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumCASLatencyTime);
        AddSensor("tRCD (RAS to CAS Delay Time)", 23, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumRASToCASDelayTime);
        AddSensor("tRP (Row Precharge Delay Time)", 24, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumRowPrechargeDelayTime);
        AddSensor("tRAS (Active to Precharge Delay Time)", 25, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumActiveToPrechargeDelayTime);
        AddSensor("tRC (Active to Active/Refresh Delay Time)", 26, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumActiveToActiveRefreshDelayTime);
        AddSensor("tRFC1 (Refresh Recovery Delay Time)", 27, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumRefreshRecoveryDelayTime1);
        AddSensor("tRFC2 (Refresh Recovery Delay Time)", 28, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumRefreshRecoveryDelayTime2);
        AddSensor("tRFC4 (Refresh Recovery Delay Time)", 29, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumRefreshRecoveryDelayTime4);
        AddSensor("tFAW (Four Activate Window Time)", 30, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumFourActivateWindowTime);
        AddSensor("tRRD_S (Activate to Activate Delay Time)", 31, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumActivateToActivateDelay_DiffGroup);
        AddSensor("tRRD_L (Activate to Activate Delay Time)", 32, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumActivateToActivateDelay_SameGroup);
        AddSensor("tCCD_L (CAS to CAS Delay Time)", 33, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumCASToCASDelay_SameGroup);
        AddSensor("tWR (Write Recovery Time)", 34, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumWriteRecoveryTime);
        AddSensor("tWTR_S (Write to Read Time)", 35, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumWriteToReadTime_DiffGroup);
        AddSensor("tWTR_L (Write to Read Time)", 36, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumWriteToReadTime_SameGroup);

        //Data
        //GetCapacity() reports whole GiB, convert to bytes for the sensor.
        AddSensor("Capacity", 50, false, SensorType.Data, accessor.GetCapacity() * 1024f * 1024f * 1024f);
    }

    private void CreateSensorsDDR5(DDR5Accessor accessor, bool hasThermalSensor)
    {
        if (hasThermalSensor)
        {
            //Temperature Resolution (fixed value)
            AddSensor("Temperature Sensor Resolution", 1, false, SensorType.Temperature, accessor.TemperatureResolution);
            AddSensor("Thermal Sensor Low Limit", 2, false, SensorType.Temperature, accessor.ThermalSensorLowLimit);
            AddSensor("Thermal Sensor High Limit", 3, false, SensorType.Temperature, accessor.ThermalSensorHighLimit);
            AddSensor("Thermal Sensor Critical Low Limit", 4, false, SensorType.Temperature, accessor.ThermalSensorCriticalLowLimit);
            AddSensor("Thermal Sensor Critical High Limit", 5, false, SensorType.Temperature, accessor.ThermalSensorCriticalHighLimit);
        }

        //Timings
        AddSensor("tCKAVGmin (Minimum Cycle Time)", 20, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumCycleTime);
        AddSensor("tCKAVGmax (Maximum Cycle Time)", 21, false, SensorType.Timing, (float)accessor.SDRAMTimings.MaximumCycleTime);
        AddSensor("tAA (CAS Latency Time)", 22, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumCASLatencyTime);
        AddSensor("tRCD (RAS to CAS Delay Time)", 23, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumRASToCASDelayTime);
        AddSensor("tRP (Row Precharge Delay Time)", 24, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumRowPrechargeDelayTime);
        AddSensor("tRAS (Active to Precharge Delay Time)", 25, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumActiveToPrechargeDelayTime);
        AddSensor("tRC (Active to Active/Refresh Delay Time)", 26, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumActiveToActiveRefreshDelayTime);
        AddSensor("tWR (Write Recovery Time)", 27, false, SensorType.Timing, (float)accessor.SDRAMTimings.MinimumWriteRecoveryTime);
        AddSensor("tRFC1 (Normal Refresh Recovery Time)", 28, false, SensorType.Timing, (float)accessor.SDRAMTimings.NormalRefreshRecoveryTime);
        AddSensor("tRFC2 (Fine Granularity Refresh Recovery Time)", 29, false, SensorType.Timing, (float)accessor.SDRAMTimings.FineGranularityRefreshRecoveryTime);
        AddSensor("tRFCsb (Same Bank Refresh Recovery Time)", 30, false, SensorType.Timing, (float)accessor.SDRAMTimings.SameBankRefreshRecoveryTime);
        AddSensor("tRFC1_dlr (Normal Refresh Recovery Time 3DS)", 31, false, SensorType.Timing, (float)accessor.SDRAMTimings.NormalRefreshRecoveryTime_3DSDifferentLogicalRank);
        AddSensor("tRFC2_dlr (Fine Granularity Refresh Recovery Time 3DS)", 32, false, SensorType.Timing, (float)accessor.SDRAMTimings.FineGranularityRefreshRecoveryTime_3DSDifferentLogicalRank);
        AddSensor("tRFCsb_dlr (Same Bank Refresh Recovery Time 3DS)", 33, false, SensorType.Timing, (float)accessor.SDRAMTimings.SameBankRefreshRecoveryTime_3DSDifferentLogicalRank);

        //Data
        //GetCapacity() reports whole GiB, convert to bytes for the sensor.
        AddSensor("Capacity", 50, false, SensorType.Data, accessor.GetCapacity() * 1024f * 1024f * 1024f);
    }

    private void AddSensor(string name, int index, bool defaultHidden, SensorType sensorType, float value)
    {
        var sensor = new Sensor(name, index, defaultHidden, sensorType, this, null, _settings)
        {
            Value = value,
        };

        ActivateSensor(sensor);
    }
}
