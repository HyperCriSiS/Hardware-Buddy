// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// Partial Copyright (C) Michael Möller <mmoeller@openhardwaremonitor.org> and Contributors.
// All Rights Reserved.

using RAMSPDToolkit.SPD.Interfaces;

namespace LibreHardwareMonitor.Hardware.Memory.Sensors;

internal class SpdThermalSensor(string name, int index, SensorType sensorType, Hardware hardware, ISettings settings, IThermalSensor thermalSensor)
    : Sensor(name, index, sensorType, hardware, settings), ISensorLimits, ICriticalSensorLimits
{
    // JEDEC specifies normal operation of DDR4 and DDR5 up to 85 °C; above, the DRAM needs a faster refresh.
    public float? HighLimit { get; private set; } = 85;

    public float? LowLimit => null;

    public float? CriticalHighLimit { get; private set; }

    public float? CriticalLowLimit => null;

    /// <summary>
    /// Takes the limits that the firmware programmed into the thermal sensor. A limit outside 60 to 125 °C is the
    /// unprogrammed default of 0 °C or not meant as a warning, so the JEDEC limit stays then.
    /// </summary>
    /// <param name="high">The upper limit of the alarm window.</param>
    /// <param name="critical">The critical limit.</param>
    public void SetLimits(float high, float critical)
    {
        if (high is >= 60 and <= 125)
            HighLimit = high;

        if (critical is >= 60 and <= 125)
            CriticalHighLimit = critical;
    }

    public bool UpdateSensor()
    {
        if (!thermalSensor.UpdateTemperature())
            return false;

        Value = thermalSensor.Temperature;

        return true;
    }
}
