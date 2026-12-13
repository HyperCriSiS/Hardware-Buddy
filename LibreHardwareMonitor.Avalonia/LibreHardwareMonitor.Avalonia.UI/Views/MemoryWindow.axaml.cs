// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using LibreHardwareMonitor.Avalonia.Mvvm.ViewModels;
using LanguageResources = LibreHardwareMonitor.Avalonia.Localization.Resources.Resources;

namespace LibreHardwareMonitor.Avalonia.UI.Views;

/// <summary>
/// Shows the memory timings in use with a description of each, and how each memory module is built. Neither changes
/// while the computer runs, so the window is filled once.
/// </summary>
public sealed partial class MemoryWindow : Window
{
    /// <summary>
    /// Initializes the window for XAML preview.
    /// </summary>
    public MemoryWindow() : this([], [])
    {
    }

    /// <summary>
    /// Initializes the window.
    /// </summary>
    /// <param name="timings">The timings in use; empty when no hardware reports them.</param>
    /// <param name="modules">The memory modules; empty when none could be read.</param>
    public MemoryWindow(IReadOnlyList<MemoryTimingViewModel> timings, IReadOnlyList<MemoryModuleViewModel> modules)
    {
        AvaloniaXamlLoader.Load(this);

        // Escape closes the window like the other dialogs of the app.
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
                Close();
        };

        Grid timingsGrid = this.FindControl<Grid>("Timings");
        Grid modulesGrid = this.FindControl<Grid>("Modules");

        foreach (string name in new[] { "TimingsTitle", "TimingsHint", "Timings" })
            this.FindControl<Control>(name).IsVisible = timings.Count > 0;

        this.FindControl<Control>("ModulesTitle").IsVisible = modules.Count > 0;

        AddLine(timingsGrid, true, LanguageResources.MemoryColumnTiming, LanguageResources.ColumnValue, LanguageResources.MemoryColumnDescription);

        foreach (MemoryTimingViewModel timing in timings)
            AddLine(timingsGrid, false, timing.Name, timing.Value, timing.Description);

        foreach (MemoryModuleViewModel module in modules)
        {
            AddLine(modulesGrid, true, module.Name);

            foreach (DetailViewModel detail in module.Details)
                AddLine(modulesGrid, false, detail.Name, detail.Value);
        }
    }

    /// <summary>
    /// Adds one line to a table. A header with one cell spans all columns.
    /// </summary>
    private static void AddLine(Grid table, bool isHeader, params string[] cells)
    {
        TableLines.Add(table, isHeader, cells.Select((text, column) => new TextBlock
        {
            Text = text,
            FontWeight = isHeader || column == 1 ? FontWeight.SemiBold : FontWeight.Normal,
            Opacity = isHeader || column < 2 ? 1 : 0.75
        }).ToArray());
    }
}
