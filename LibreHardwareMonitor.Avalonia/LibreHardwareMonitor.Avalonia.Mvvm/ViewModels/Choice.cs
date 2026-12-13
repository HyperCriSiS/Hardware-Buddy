// SPDX-License-Identifier: MPL-2.0

namespace LibreHardwareMonitor.Avalonia.Mvvm.ViewModels;

/// <summary>
/// An entry of a choice list in the options.
/// </summary>
/// <typeparam name="T">The type of the value the entry stands for.</typeparam>
/// <param name="Value">The value the entry stands for.</param>
/// <param name="Name">The localized display name.</param>
public sealed record Choice<T>(T Value, string Name);
