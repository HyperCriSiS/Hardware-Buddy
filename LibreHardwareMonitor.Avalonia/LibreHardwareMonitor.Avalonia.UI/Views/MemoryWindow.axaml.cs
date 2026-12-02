// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using LibreHardwareMonitor.Avalonia.Mvvm.ViewModels;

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

        Grid timingsGrid = this.FindControl<Grid>("Timings");
        Grid modulesGrid = this.FindControl<Grid>("Modules");

        foreach (string name in new[] { "TimingsTitle", "TimingsHint", "Timings" })
            this.FindControl<Control>(name).IsVisible = timings.Count > 0;

        this.FindControl<Control>("ModulesTitle").IsVisible = modules.Count > 0;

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
    /// Adds one line to a table. A heading spans all columns.
    /// </summary>
    private static void AddLine(Grid table, bool isHeading, params string[] cells)
    {
        int line = table.RowDefinitions.Count;
        table.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

        for (int column = 0; column < cells.Length; column++)
        {
            bool isLast = column == cells.Length - 1;
            TextBlock text = new()
            {
                Text = cells[column],
                Margin = new Thickness(0, isHeading && line > 0 ? 12 : 0, isLast ? 0 : 20, 8),
                FontWeight = isHeading || column == 1 ? FontWeight.SemiBold : FontWeight.Normal,
                Opacity = isHeading || column < 2 ? 1 : 0.75,
                TextWrapping = isLast ? TextWrapping.Wrap : TextWrapping.NoWrap
            };

            Grid.SetRow(text, line);
            Grid.SetColumn(text, column);
            if (isHeading)
                Grid.SetColumnSpan(text, table.ColumnDefinitions.Count);

            table.Children.Add(text);
        }
    }
}
