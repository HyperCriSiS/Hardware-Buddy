// SPDX-License-Identifier: MPL-2.0

using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using LibreHardwareMonitor.Avalonia.Mvvm.ViewModels;
using LanguageResources = LibreHardwareMonitor.Avalonia.Localization.Resources.Resources;

namespace LibreHardwareMonitor.Avalonia.UI.Views;

/// <summary>
/// Shows the SMART values of one drive with units and a description of each value, and follows their changes.
/// </summary>
public sealed partial class SmartWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private readonly string _identifier;
    private readonly Grid _table;
    private readonly StackPanel _verdict;
    private IReadOnlyList<SmartRowViewModel> _rows = [];

    /// <summary>
    /// Initializes the window for XAML preview.
    /// </summary>
    public SmartWindow() : this(new MainWindowViewModel(), string.Empty)
    {
    }

    /// <summary>
    /// Initializes the window for a drive.
    /// </summary>
    /// <param name="viewModel">The view model that holds the latest readings.</param>
    /// <param name="identifier">The hardware identifier of the drive.</param>
    public SmartWindow(MainWindowViewModel viewModel, string identifier)
    {
        AvaloniaXamlLoader.Load(this);

        // Escape closes the window like the other dialogs of the app.
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
                Close();
        };

        _viewModel = viewModel;
        _identifier = identifier;
        _table = this.FindControl<Grid>("Table");
        _verdict = this.FindControl<StackPanel>("Verdict");

        viewModel.Updated += Refresh;
        Closed += (_, _) => viewModel.Updated -= Refresh;
        Refresh();
    }

    /// <summary>
    /// Shows the latest values. When the drive is gone, the last values stay.
    /// </summary>
    private void Refresh()
    {
        (string name, SmartVerdictViewModel verdict, IReadOnlyList<SmartRowViewModel> rows, DateOnly? since) = _viewModel.GetSmartTable(_identifier);
        if (rows.Count == 0)
            return;

        if (!Equals(verdict, _verdict.DataContext))
            _verdict.DataContext = verdict;

        if (rows.SequenceEqual(_rows))
            return;

        _rows = rows;
        Title = LanguageResources.SmartTitle + ": " + name;

        // Only ATA drives have normalized values.
        bool hasNormalized = rows.Any(row => row.Normalized != null);

        _table.Children.Clear();
        _table.RowDefinitions.Clear();

        // The change column appears with the second day of history.
        AddLine(true, LanguageResources.SmartColumnId, LanguageResources.SmartColumnName, LanguageResources.SmartColumnValue,
                since == null ? null : string.Format(CultureInfo.CurrentCulture, LanguageResources.SmartColumnChange, since),
                hasNormalized ? LanguageResources.SmartColumnNormalized : null, LanguageResources.SmartColumnDescription);

        foreach (SmartRowViewModel row in rows)
            AddLine(false, row.Id, row.Name, row.Value, row.Change, row.Normalized, row.Description);
    }

    /// <summary>
    /// Adds one line to the table.
    /// </summary>
    private void AddLine(bool isHeader, params string[] cells)
    {
        TableLines.Add(_table, isHeader, cells.Select((text, column) => text == null ? null : new TextBlock
        {
            Text = text,
            FontWeight = isHeader || column == 2 ? FontWeight.SemiBold : FontWeight.Normal,
            Opacity = isHeader || column is 1 or 2 ? 1 : 0.75
        }).ToArray());
    }
}
