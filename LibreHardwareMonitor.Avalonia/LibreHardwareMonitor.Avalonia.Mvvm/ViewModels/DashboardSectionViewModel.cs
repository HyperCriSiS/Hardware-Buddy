// SPDX-License-Identifier: MPL-2.0

namespace LibreHardwareMonitor.Avalonia.Mvvm.ViewModels;

/// <summary>
/// Represents one category of the dashboard with its tiles.
/// </summary>
/// <param name="Name">The name of the category, or an empty string for the tiles without one.</param>
/// <param name="Title">The heading shown above the tiles.</param>
/// <param name="ShowTitle">Whether the heading is shown, which is the case once any category exists.</param>
/// <param name="Tiles">The tiles of the category, in display order.</param>
public sealed record DashboardSectionViewModel(string Name, string Title, bool ShowTitle, IReadOnlyList<DashboardTileViewModel> Tiles)
{
    /// <summary>
    /// Gets whether this is a named category that can be renamed, moved and removed.
    /// </summary>
    public bool HasName => Name.Length > 0;

    /// <summary>
    /// Gets whether the heading of the tiles without category is shown.
    /// </summary>
    public bool ShowPlainTitle => ShowTitle && !HasName;
}
