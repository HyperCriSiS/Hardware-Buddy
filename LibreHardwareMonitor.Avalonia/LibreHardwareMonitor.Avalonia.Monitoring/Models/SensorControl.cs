// SPDX-License-Identifier: MPL-2.0

namespace LibreHardwareMonitor.Avalonia.Monitoring.Models;

/// <summary>
/// The control of a fan or pump that accepts a fixed duty cycle.
/// </summary>
/// <param name="Min">The lowest duty cycle in percent the device accepts.</param>
/// <param name="Max">The highest duty cycle in percent the device accepts.</param>
/// <param name="FixedValue">The duty cycle the user fixed, or null while the hardware controls it.</param>
public sealed record SensorControl(float Min, float Max, float? FixedValue);
