// SPDX-License-Identifier: MPL-2.0

namespace LibreHardwareMonitor.Avalonia.Monitoring.Models;

/// <summary>
/// A kind of hardware that the monitor can read or leave alone.
/// </summary>
public enum HardwareGroup
{
    Motherboard,
    Cpu,
    Memory,
    Gpu,
    Storage,
    Network,
    Controller,
    Psu,
    Battery,
    PowerMonitor
}
