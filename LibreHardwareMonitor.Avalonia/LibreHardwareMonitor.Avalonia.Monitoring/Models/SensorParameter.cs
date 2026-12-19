// SPDX-License-Identifier: MPL-2.0

namespace LibreHardwareMonitor.Avalonia.Monitoring.Models;

/// <summary>
/// A number the hardware library uses to turn the raw reading of a sensor into its value, such as a temperature offset.
/// </summary>
/// <param name="Name">The name with the unit, such as "Offset [°C]".</param>
/// <param name="Description">What the number does.</param>
/// <param name="Value">The number in use.</param>
/// <param name="DefaultValue">The number the library uses without a choice of the user.</param>
public sealed record SensorParameter(string Name, string Description, float Value, float DefaultValue);
