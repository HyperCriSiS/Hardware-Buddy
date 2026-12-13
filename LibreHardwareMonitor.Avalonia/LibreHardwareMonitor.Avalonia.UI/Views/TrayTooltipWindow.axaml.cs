// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using LibreHardwareMonitor.Avalonia.Mvvm.ViewModels;

namespace LibreHardwareMonitor.Avalonia.UI.Views;

/// <summary>
/// Lists the sensors chosen for the tooltip of the notification area icon, to sort or remove them, with a preview of
/// the tooltip.
/// </summary>
public sealed partial class TrayTooltipWindow : Window
{
    private readonly MainWindowViewModel _viewModel;

    /// <summary>
    /// Initializes the window for the designer.
    /// </summary>
    public TrayTooltipWindow()
    {
        AvaloniaXamlLoader.Load(this);

        // The window grows with its list, but not past the screen; the list scrolls instead.
        Opened += (_, _) =>
        {
            if (Screens.ScreenFromWindow(this) is { } screen)
                MaxHeight = screen.WorkingArea.Height / screen.Scaling * 0.9;
        };
    }

    /// <summary>
    /// Initializes the window with the sensors of the view model. While it is open the preview follows the values; the
    /// list stays as it is, so a click on one of its buttons is never lost to a rebuild.
    /// </summary>
    /// <param name="viewModel">The view model of the main window.</param>
    public TrayTooltipWindow(MainWindowViewModel viewModel) : this()
    {
        _viewModel = viewModel;
        _viewModel.Updated += RefreshPreview;
        Closed += (_, _) => _viewModel.Updated -= RefreshPreview;
        Refresh();
    }

    /// <summary>
    /// Shows the chosen sensors and the tooltip text.
    /// </summary>
    private void Refresh()
    {
        IReadOnlyList<TrayTooltipSensor> sensors = _viewModel.GetTrayTooltipSensors();
        this.FindControl<ItemsControl>("SensorList").ItemsSource = sensors;
        this.FindControl<TextBlock>("EmptyText").IsVisible = sensors.Count == 0;
        this.FindControl<Button>("RemoveAllButton").IsEnabled = sensors.Count > 0;
        RefreshPreview();
    }

    /// <summary>
    /// Shows the tooltip text with the latest values.
    /// </summary>
    private void RefreshPreview()
    {
        this.FindControl<TextBlock>("PreviewText").Text = _viewModel.GetTrayText();
    }

    private void OnMoveUpClick(object sender, RoutedEventArgs e)
    {
        _viewModel.MoveInTrayTooltip((string)((Control)sender).Tag, -1);
        Refresh();
    }

    private void OnMoveDownClick(object sender, RoutedEventArgs e)
    {
        _viewModel.MoveInTrayTooltip((string)((Control)sender).Tag, 1);
        Refresh();
    }

    private void OnRemoveClick(object sender, RoutedEventArgs e)
    {
        _viewModel.RemoveFromTrayTooltip([(string)((Control)sender).Tag]);
        Refresh();
    }

    private void OnRemoveAllClick(object sender, RoutedEventArgs e)
    {
        _viewModel.RemoveFromTrayTooltip(null);
        Refresh();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
