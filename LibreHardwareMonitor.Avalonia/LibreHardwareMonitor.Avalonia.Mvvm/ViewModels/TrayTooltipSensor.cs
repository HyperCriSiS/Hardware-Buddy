// SPDX-License-Identifier: MPL-2.0

namespace LibreHardwareMonitor.Avalonia.Mvvm.ViewModels;

/// <summary>
/// A sensor chosen for the tooltip of the notification area icon.
/// </summary>
/// <param name="Identifier">The identifier of the sensor.</param>
/// <param name="Name">The name of the sensor, or its identifier when it is not present.</param>
/// <param name="Hardware">The name of its hardware, or null when it is not present.</param>
public sealed record TrayTooltipSensor(string Identifier, string Name, string Hardware);
