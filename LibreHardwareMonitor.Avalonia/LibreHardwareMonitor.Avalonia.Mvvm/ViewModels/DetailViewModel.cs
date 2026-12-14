// SPDX-License-Identifier: MPL-2.0

namespace LibreHardwareMonitor.Avalonia.Mvvm.ViewModels;

/// <summary>
/// Represents a named detail of the selected tree node.
/// </summary>
/// <param name="Name">The name of the detail.</param>
/// <param name="Value">The displayed value.</param>
/// <param name="IsFirstAdvanced">Whether this is the first advanced detail, which starts the advanced section.</param>
/// <param name="IsHeading">Whether this is a heading in a summary, above the rows it names.</param>
public sealed record DetailViewModel(string Name, string Value, bool IsFirstAdvanced = false, bool IsHeading = false);

/// <summary>
/// Represents the summary of one hardware: the few values that say how it is doing right now.
/// </summary>
/// <param name="Title">The name of the hardware.</param>
/// <param name="Rows">The values.</param>
public sealed record SummaryCardViewModel(string Title, IReadOnlyList<DetailViewModel> Rows);
