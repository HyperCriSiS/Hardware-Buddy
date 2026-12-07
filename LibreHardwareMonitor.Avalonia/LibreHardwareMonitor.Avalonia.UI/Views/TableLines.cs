// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace LibreHardwareMonitor.Avalonia.UI.Views;

/// <summary>
/// Fills a grid with the class "table" line by line, so the columns of all lines share their widths. The lines and
/// backgrounds come from the table styles in App.axaml.
/// </summary>
internal static class TableLines
{
    /// <summary>
    /// Adds one line. A header and every second line below it get a background.
    /// </summary>
    /// <param name="table">The grid to fill.</param>
    /// <param name="isHeader">Whether the line is a header.</param>
    /// <param name="cells">The cells by column, null for an empty column. The last cell fills the rest of the line and wraps.</param>
    public static void Add(Grid table, bool isHeader, params TextBlock[] cells)
    {
        int line = table.RowDefinitions.Count;
        int columns = table.ColumnDefinitions.Count;
        int header = table.Children.Where(child => child.Classes.Contains("header")).Select(Grid.GetRow).DefaultIfEmpty(-1).Max();
        table.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

        if (isHeader || (line - header) % 2 == 0)
        {
            Border band = new();
            band.Classes.Add(isHeader ? "header" : "stripe");
            Grid.SetRow(band, line);
            Grid.SetColumnSpan(band, columns);
            table.Children.Add(band);
        }

        for (int column = 0; column < cells.Length; column++)
        {
            if (cells[column] == null)
                continue;

            bool isLast = column == cells.Length - 1;
            cells[column].TextWrapping = isLast ? TextWrapping.Wrap : TextWrapping.NoWrap;

            // Each cell draws the lines on its left and below, the first line also the one above and the last cell the
            // one on its right, so together they draw the frame too.
            Border cell = new()
            {
                BorderThickness = new Thickness(1, line == 0 ? 1 : 0, isLast ? 1 : 0, 1),
                Child = cells[column]
            };

            Grid.SetRow(cell, line);
            Grid.SetColumn(cell, column);
            Grid.SetColumnSpan(cell, isLast ? columns - column : 1);
            table.Children.Add(cell);
        }
    }
}
