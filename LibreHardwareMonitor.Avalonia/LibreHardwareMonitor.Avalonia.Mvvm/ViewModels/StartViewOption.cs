// SPDX-License-Identifier: MPL-2.0

using LibreHardwareMonitor.Avalonia.Mvvm.Services;

namespace LibreHardwareMonitor.Avalonia.Mvvm.ViewModels;

/// <summary>
/// Represents a selectable view for the start of the program.
/// </summary>
/// <param name="View">The view shown after the start.</param>
/// <param name="Name">The localized display name.</param>
public sealed record StartViewOption(StartView View, string Name)
{
    /// <summary>
    /// Returns the display name, which is also used by assistive technologies.
    /// </summary>
    /// <returns>The localized display name.</returns>
    public override string ToString()
    {
        return Name;
    }
}
