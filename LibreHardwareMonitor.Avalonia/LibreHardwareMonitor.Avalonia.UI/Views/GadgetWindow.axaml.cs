// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using LibreHardwareMonitor.Avalonia.Mvvm.ViewModels;

namespace LibreHardwareMonitor.Avalonia.UI.Views;

/// <summary>
/// A small window that stays on top and shows the pinned sensors.
/// </summary>
public sealed partial class GadgetWindow : Window
{
    /// <summary>
    /// Initializes the window for XAML preview.
    /// </summary>
    public GadgetWindow()
    {
        AvaloniaXamlLoader.Load(this);

        // Escape closes the window like the other dialogs of the app.
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
                Close();
        };

        // The window grows with its list, but not past the screen; the list scrolls instead.
        Opened += (_, _) =>
        {
            if (Screens.ScreenFromWindow(this) is { } screen)
                MaxHeight = screen.WorkingArea.Height / screen.Scaling * 0.9;
        };
    }

    /// <summary>
    /// Initializes the window with the main window state and places it where it was last.
    /// </summary>
    /// <param name="viewModel">The main window state with the pinned sensors.</param>
    public GadgetWindow(MainWindowViewModel viewModel) : this()
    {
        DataContext = viewModel;

        // A position on a monitor that is gone would put the gadget out of reach, as it has no taskbar button.
        if (viewModel.GadgetPosition is { } position &&
            Screens.All.Any(screen => screen.Bounds.Contains(new PixelPoint(position.X + 20, position.Y + 10))))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = new PixelPoint(position.X, position.Y);
        }

        PositionChanged += (_, e) => viewModel.GadgetPosition = (e.Point.X, e.Point.Y);
    }

    /// <summary>
    /// Moves the window while the left button is held.
    /// </summary>
    private void OnPointerPressed(object sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
        }
    }

    /// <summary>
    /// Turns the gadget off.
    /// </summary>
    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.IsGadgetVisible = false;
        }
    }
}
