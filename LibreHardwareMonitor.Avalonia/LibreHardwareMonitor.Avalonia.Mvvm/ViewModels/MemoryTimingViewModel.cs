// SPDX-License-Identifier: MPL-2.0

namespace LibreHardwareMonitor.Avalonia.Mvvm.ViewModels;

/// <summary>
/// Represents one memory timing in use.
/// </summary>
/// <param name="Name">The name of the timing, such as "tCL".</param>
/// <param name="Value">The value, in clock cycles unless it says otherwise.</param>
/// <param name="Description">What the timing means; empty when unknown.</param>
public sealed record MemoryTimingViewModel(string Name, string Value, string Description);

/// <summary>
/// Represents one memory module with what its SPD says about it.
/// </summary>
/// <param name="Name">The name of the module.</param>
/// <param name="Details">The properties of the module.</param>
public sealed record MemoryModuleViewModel(string Name, IReadOnlyList<DetailViewModel> Details);
