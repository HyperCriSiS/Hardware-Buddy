// SPDX-License-Identifier: MPL-2.0

using CommunityToolkit.Mvvm.ComponentModel;
using LibreHardwareMonitor.Avalonia.Monitoring.Models;

namespace LibreHardwareMonitor.Avalonia.Mvvm.ViewModels;

/// <summary>
/// A kind of hardware in the options that the app reads or leaves alone.
/// </summary>
public sealed class HardwareGroupOption : ObservableObject
{
    private readonly Action _changed;
    private bool _isEnabled = true;

    /// <summary>
    /// Initializes the option.
    /// </summary>
    /// <param name="group">The kind of hardware.</param>
    /// <param name="name">The localized display name.</param>
    /// <param name="changed">Called when the user switches the option.</param>
    public HardwareGroupOption(HardwareGroup group, string name, Action changed)
    {
        Group = group;
        Name = name;
        _changed = changed;
    }

    /// <summary>
    /// Gets the kind of hardware.
    /// </summary>
    public HardwareGroup Group { get; }

    /// <summary>
    /// Gets the localized display name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets or sets whether the app reads this kind of hardware.
    /// </summary>
    public bool IsEnabled
    {
        get { return _isEnabled; }
        set
        {
            if (SetProperty(ref _isEnabled, value))
                _changed();
        }
    }
}
