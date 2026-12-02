// SPDX-License-Identifier: MPL-2.0

namespace LibreHardwareMonitor.Avalonia.Mvvm.ViewModels;

/// <summary>
/// Represents one line of the SMART table of a drive.
/// </summary>
/// <param name="Id">The attribute number as two hexadecimal digits.</param>
/// <param name="Name">The attribute name.</param>
/// <param name="Value">The raw value with its unit.</param>
/// <param name="Normalized">The normalized value, its worst reading and its threshold, or null for drives without them.</param>
/// <param name="Description">What the value means.</param>
/// <param name="Change">How far the value moved since the day it is compared with, or null when it did not.</param>
public sealed record SmartRowViewModel(string Id, string Name, string Value, string Normalized, string Description, string Change = null);
