// SPDX-License-Identifier: MPL-2.0

using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Avalonia.Threading;
using BlackSharp.UI.Avalonia.Controls;
using BlackSharp.UI.Avalonia.TreeDataGrid;
using BlackSharp.UI.Avalonia.TreeDataGrid.Selection;
using LibreHardwareMonitor.Avalonia.Monitoring.Models;
using LibreHardwareMonitor.Avalonia.Mvvm.Services;
using LibreHardwareMonitor.Avalonia.Mvvm.ViewModels;
using LibreHardwareMonitor.Avalonia.UI.MockData;
using LibreHardwareMonitor.Avalonia.UI.Services;
using AvaloniaApplication = Avalonia.Application;
using LanguageResources = LibreHardwareMonitor.Avalonia.Localization.Resources.Resources;

namespace LibreHardwareMonitor.Avalonia.UI.Views;

/// <summary>
/// Presents hardware and sensors in a hierarchical data grid.
/// </summary>
public sealed partial class MainWindow : DecoratedWindow
{
    /// <summary>
    /// Tracks the selected rows, because the tree only exposes the first selected item.
    /// </summary>
    private readonly HashSet<SensorTreeNodeViewModel> _selectedNodes = new();

    /// <summary>
    /// Initializes the window for XAML preview and runtime construction.
    /// </summary>
    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);

        SizeChanged += (_, e) => UpdateDetailsLayout(e.NewSize.Width);

        ScrollViewer dashboard = this.FindControl<ScrollViewer>("DashboardView");
        dashboard.AddHandler(DragDrop.DragOverEvent, OnDashboardDragOver);
        dashboard.AddHandler(DragDrop.DropEvent, OnDashboardDrop);
        dashboard.AddHandler(DragDrop.DragLeaveEvent, OnDashboardDragLeave);

        if (Design.IsDesignMode)
        {
            DataContext = MainWindowDesignData.MainWindow;
        }
    }

    /// <summary>
    /// Initializes the window with live sensor presentation state.
    /// </summary>
    /// <param name="viewModel">The sensor tree and status to display.</param>
    /// <param name="startMinimized">Whether the window starts minimized whatever the options say, as after an update
    /// while it was not in view.</param>
    public MainWindow(MainWindowViewModel viewModel, bool startMinimized = false) : this()
    {
        DataContext = viewModel;

        // The window opens where and as large as it was closed, if its title bar is still on a screen. Without a size
        // of its own and without the details pane it opens as narrow as the Details button leaves it.
        if (viewModel.WindowSize is { } size)
        {
            Width = Math.Max(MinWidth, size.Width);
            Height = Math.Max(MinHeight, size.Height);
        }
        else if (!viewModel.IsDetailsVisible)
        {
            Width = Math.Max(MinWidth, Width - GetDetailsSpace(viewModel));
        }

        if (viewModel.WindowPosition is { } position && IsOnScreen(new PixelPoint(position.X, position.Y)))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = new PixelPoint(position.X, position.Y);
        }

        if (viewModel.IsWindowMaximized)
            WindowState = WindowState.Maximized;

        // Windows reports the place and size of a window it maximizes or minimizes before the new state, so the window
        // checks its state after Windows reported it.
        PositionChanged += (_, e) => Dispatcher.UIThread.Post(() =>
        {
            if (WindowState == WindowState.Normal)
                viewModel.WindowPosition = (e.Point.X, e.Point.Y);
        });
        SizeChanged += (_, e) => Dispatcher.UIThread.Post(() =>
        {
            if (WindowState == WindowState.Normal)
                viewModel.WindowSize = (e.NewSize.Width, e.NewSize.Height);
        });

        SetUpColumns(viewModel);
        SetUpChoices(this.FindControl<DropDownButton>("GroupingButton"), viewModel.Groupings, () => viewModel.SelectedGrouping, choice => viewModel.SelectedGrouping = choice);

        // Minimizing after the window opened also hides it to the notification area when that option is on. Showing the
        // window from there raises Opened again, so only the first opening minimizes it.
        if (viewModel.StartMinimized || startMinimized)
        {
            void MinimizeOnce(object sender, EventArgs e)
            {
                Opened -= MinimizeOnce;
                WindowState = WindowState.Minimized;
            }

            Opened += MinimizeOnce;
        }

        // The close button, Alt+F4 and the window menu send this command. Other programs that end the app send only the
        // close message, which still ends it.
        Win32Properties.AddWndProcHookCallback(this, (IntPtr _, uint message, IntPtr command, IntPtr _, ref bool handled) =>
        {
            const uint WM_SYSCOMMAND = 0x0112;
            const long SC_CLOSE = 0xF060;

            if (message == WM_SYSCOMMAND && (command.ToInt64() & 0xFFF0) == SC_CLOSE && viewModel.IsMinimizeOnClose)
            {
                handled = true;
                WindowState = WindowState.Minimized;
            }

            return IntPtr.Zero;
        });
    }

    /// <summary>
    /// Hides the window to the notification area when it is minimized and the option is on.
    /// </summary>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        // A window minimized while maximized opens maximized again.
        if (change.Property == WindowStateProperty && WindowState != WindowState.Minimized && DataContext is MainWindowViewModel model)
            model.IsWindowMaximized = WindowState == WindowState.Maximized;

        if (change.Property == WindowStateProperty &&
            WindowState == WindowState.Minimized &&
            DataContext is MainWindowViewModel { IsTrayIconEnabled: true, IsMinimizeToTray: true })
        {
            HideToTray();
        }
    }

    /// <summary>
    /// The windows opened from this one, such as SMART or the report, that went to the notification area with it.
    /// </summary>
    private IReadOnlyList<Window> _hiddenWindows = [];

    /// <summary>
    /// The open settings window, so that the options button brings it to the front instead of opening a second one.
    /// </summary>
    private SettingsWindow _settingsWindow;

    /// <summary>
    /// The open sensor mapping assistant, or null. Its windows would share one measurement, so there is only one.
    /// </summary>
    private SensorMappingWindow _mappingWindow;

    /// <summary>
    /// Hides the window to the notification area. Avalonia hides the windows opened from it as well and lets go of them,
    /// so they are kept to come back with it. With a dialog open the window only minimizes, as hiding would cancel the dialog.
    /// </summary>
    private void HideToTray()
    {
        static bool HasDialog(Window window) => window.OwnedWindows.Any(owned => owned.IsDialog || HasDialog(owned));

        if (HasDialog(this))
        {
            WindowState = WindowState.Minimized;
            return;
        }

        _hiddenWindows = OwnedWindows;
        Hide();
    }

    /// <summary>
    /// Gets whether the middle of the title bar of a window at this position lies on a screen, which is no longer the case
    /// after the screen it was on was removed, for example.
    /// </summary>
    /// <param name="position">The top left corner of the window in pixels.</param>
    /// <returns>True if the window can be grabbed at its title bar.</returns>
    private bool IsOnScreen(PixelPoint position)
    {
        // Half the width in device-independent pixels is at most half the width in pixels, so the point lies on the title bar.
        PixelPoint titleBar = new(position.X + (int)(Width / 2), position.Y + 10);

        return Screens.All.Any(screen => screen.WorkingArea.Contains(titleBar));
    }

    /// <summary>
    /// Shows the columns the user chose, with the widths the user gave them, and keeps both up to date.
    /// </summary>
    /// <param name="viewModel">The view choices.</param>
    private void SetUpColumns(MainWindowViewModel viewModel)
    {
        TreeDataGrid tree = this.FindControl<TreeDataGrid>("SensorTree");

        foreach (TreeDataGridColumn column in tree.Columns)
        {
            string name = (string)column.Tag;
            column.IsVisible = viewModel.IsColumnVisible(name);

            if (viewModel.ColumnWidths.TryGetValue(name, out string width) && ParseWidth(width) is { } length)
                column.Width = length;

            // Dragging the edge between two columns moves width from one to the other, dragging the right edge of the last
            // column gives it a width in pixels, and a double click on an edge fits the column to its content.
            column.PropertyChanged += (_, e) =>
            {
                if (e.Property == TreeDataGridColumn.WidthProperty)
                    viewModel.ColumnWidths[name] = column.Width.ToString();
            };
        }

        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(MainWindowViewModel.ShowValueColumn) or nameof(MainWindowViewModel.ShowMinColumn) or
                nameof(MainWindowViewModel.ShowMaxColumn) or nameof(MainWindowViewModel.ShowAverageColumn))
            {
                foreach (TreeDataGridColumn column in tree.Columns)
                    column.IsVisible = viewModel.IsColumnVisible((string)column.Tag);
            }
        };
    }

    /// <summary>
    /// Reads a stored column width: "Auto", a width in pixels such as "120", or a share of the tree width such as "1.5*".
    /// </summary>
    /// <param name="width">The stored width.</param>
    /// <returns>The width, or null if the text is not one.</returns>
    private static GridLength? ParseWidth(string width)
    {
        try
        {
            GridLength length = GridLength.Parse(width);
            return length.Value < 100000 ? length : null;
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>
    /// Shows the window again, for example after a click on the notification area icon, maximized if it was before.
    /// </summary>
    public void Restore()
    {
        // A hidden window is shown in the state last set here, not in the one Windows may have given it since, so the window
        // is told again whether it comes back maximized.
        if (!IsVisible || WindowState == WindowState.Minimized)
            WindowState = DataContext is MainWindowViewModel { IsWindowMaximized: true } ? WindowState.Maximized : WindowState.Normal;

        Show();

        foreach (Window window in _hiddenWindows)
            window.Show(this);

        _hiddenWindows = [];
        Activate();
    }

    /// <summary>
    /// Hides the window to the notification area, or shows it again if it is hidden or minimized.
    /// </summary>
    public void ShowOrHide()
    {
        if (IsVisible && WindowState != WindowState.Minimized)
            HideToTray();
        else
            Restore();
    }

    /// <summary>
    /// Window width below which the details pane moves below the tree, so the value columns stay visible.
    /// </summary>
    private const double NarrowWidth = 900;

    /// <summary>
    /// Places the details pane beside the tree in wide windows and below it in narrow ones.
    /// </summary>
    /// <param name="width">The current window width.</param>
    private void UpdateDetailsLayout(double width)
    {
        ScrollViewer pane = this.FindControl<ScrollViewer>("DetailsPane");
        if (pane == null)
        {
            return;
        }

        bool isNarrow = width < NarrowWidth;
        double detailsWidth = DataContext is MainWindowViewModel viewModel ? ClampDetailsWidth(viewModel.DetailsWidth, width) : MainWindowDefaults.DetailsWidth;

        if (this.FindControl<Border>("DetailsSplitter") is { } splitter)
        {
            // Below the tree the pane takes the full width, so there is nothing to drag.
            splitter.IsHitTestVisible = !isNarrow;
            splitter.Opacity = isNarrow ? 0 : 1;
        }

        Grid.SetRow(pane, isNarrow ? 2 : 1);
        Grid.SetColumn(pane, isNarrow ? 0 : 1);
        Grid.SetColumnSpan(pane, isNarrow ? 2 : 1);
        pane.Width = isNarrow ? double.NaN : detailsWidth;
        pane.MaxHeight = isNarrow ? 200 : double.PositiveInfinity;
        pane.Margin = isNarrow ? new Thickness(12, 0, 12, 12) : new Thickness(0, 12, 12, 12);
    }

    /// <summary>
    /// The narrowest details pane and the width the tree keeps at least.
    /// </summary>
    private const double MinDetailsWidth = 200;

    private const double MinTreeWidth = 400;

    private double _dragStartX;
    private double _dragStartWidth;
    private bool _isDraggingDetails;

    /// <summary>
    /// Keeps the details pane between its minimum width and the space the tree needs.
    /// </summary>
    private static double ClampDetailsWidth(double width, double windowWidth)
    {
        double max = Math.Max(MinDetailsWidth, windowWidth - MinTreeWidth);
        return Math.Clamp(width, MinDetailsWidth, max);
    }

    /// <summary>
    /// The margin between the details pane and the right edge of the window.
    /// </summary>
    private const double DetailsMargin = 12;

    /// <summary>
    /// Gets the width the details pane takes beside the tree, with its margin.
    /// </summary>
    private static double GetDetailsSpace(MainWindowViewModel viewModel) => Math.Max(MinDetailsWidth, viewModel.DetailsWidth) + DetailsMargin;

    /// <summary>
    /// Makes the window wider by the details pane when the pane is shown and narrower when it is hidden, so the tree keeps
    /// its width. A maximized window keeps its size.
    /// </summary>
    private void OnDetailsClick(object sender, RoutedEventArgs e)
    {
        if (WindowState != WindowState.Normal || DataContext is not MainWindowViewModel viewModel || this.FindControl<ScrollViewer>("DetailsPane") is not { } pane)
            return;

        double width = Bounds.Width;

        if (viewModel.IsDetailsVisible)
        {
            width += GetDetailsSpace(viewModel);

            // The window grows at most to the working area of its screen and moves left when it would reach past it.
            if (Screens.ScreenFromWindow(this) is { } screen)
            {
                PixelRect area = screen.WorkingArea;
                double frame = (FrameSize?.Width ?? Bounds.Width) - Bounds.Width;
                width = Math.Max(Bounds.Width, Math.Min(width, area.Width / DesktopScaling - frame));

                int overflow = Position.X + (int)Math.Ceiling((width + frame) * DesktopScaling) - area.Right;
                if (overflow > 0)
                    Position = new PixelPoint(Math.Max(area.X, Position.X - overflow), Position.Y);
            }
        }
        else if (!double.IsNaN(pane.Width))
        {
            // Only a pane beside the tree gives its width back; below the tree, in narrow windows, it takes none.
            width = Math.Max(MinWidth, width - pane.Width - DetailsMargin);
        }

        // Placing the pane for the new width right away keeps it from showing below the tree for a moment.
        UpdateDetailsLayout(width);
        Width = width;
    }

    /// <summary>
    /// Starts resizing the details pane.
    /// </summary>
    private void OnDetailsSplitterPressed(object sender, PointerPressedEventArgs e)
    {
        if (sender is Border splitter && splitter.IsHitTestVisible && this.FindControl<ScrollViewer>("DetailsPane") is { } pane &&
            e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _isDraggingDetails = true;
            _dragStartX = e.GetPosition(this).X;
            _dragStartWidth = pane.Bounds.Width;
            e.Pointer.Capture(splitter);
            e.Handled = true;
        }
    }

    /// <summary>
    /// Resizes the details pane while dragging; moving left makes it wider.
    /// </summary>
    private void OnDetailsSplitterMoved(object sender, PointerEventArgs e)
    {
        if (_isDraggingDetails && this.FindControl<ScrollViewer>("DetailsPane") is { } pane)
        {
            pane.Width = ClampDetailsWidth(_dragStartWidth + (_dragStartX - e.GetPosition(this).X), Bounds.Width);
        }
    }

    /// <summary>
    /// Finishes resizing and stores the width.
    /// </summary>
    private void OnDetailsSplitterReleased(object sender, PointerReleasedEventArgs e)
    {
        if (!_isDraggingDetails)
            return;

        _isDraggingDetails = false;
        e.Pointer.Capture(null);

        if (DataContext is MainWindowViewModel viewModel && this.FindControl<ScrollViewer>("DetailsPane") is { } pane)
        {
            viewModel.DetailsWidth = pane.Width;
            viewModel.SaveSettings();
        }
    }

    /// <summary>
    /// Shows the memory timings in use and the memory modules in a window of their own.
    /// </summary>
    private void OnMemoryClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            (IReadOnlyList<MemoryTimingViewModel> timings, IReadOnlyList<MemoryModuleViewModel> modules) = viewModel.GetMemoryTable();
            new MemoryWindow(timings, modules).Show(this);
        }
    }

    /// <summary>
    /// Shows the SMART values of the drive that belongs to the selected node in a window of their own.
    /// </summary>
    private void OnSmartClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel { SmartIdentifier: { } identifier } viewModel)
        {
            new SmartWindow(viewModel, identifier).Show(this);
        }
    }

    /// <summary>
    /// Shows the anonymized hardware report for review before it is saved or copied.
    /// </summary>
    private async void OnReportClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel { ReportProvider: { } provider })
        {
            string text;
            try
            {
                text = await provider();
            }
            catch (Exception exception)
            {
                // A device may fail while it writes its part, or the app may be closing.
                text = string.Format(CultureInfo.CurrentCulture, LanguageResources.ReportFailedFormat, exception.Message);
            }

            ReportWindow report = new(text);

            // The window may have gone to the notification area while the report was built; the report then comes with it.
            if (IsVisible)
                report.Show(this);
            else
                _hiddenWindows = [.. _hiddenWindows, report];
        }
    }

    /// <summary>
    /// Offers the sensor mapping assistant only while the board has temperature sensors without a name.
    /// </summary>
    private void OnMoreOpening(object sender, EventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
            this.FindControl<MenuItem>("MappingItem").IsVisible = viewModel.HasUnnamedBoardSensors;
    }

    /// <summary>
    /// Opens the sensor mapping assistant.
    /// </summary>
    /// <param name="sender">The button.</param>
    /// <param name="e">The click event.</param>
    private void OnMappingClick(object sender, RoutedEventArgs e)
    {
        if (_mappingWindow != null)
        {
            _mappingWindow.Activate();
            return;
        }

        if (DataContext is MainWindowViewModel viewModel)
        {
            _mappingWindow = new SensorMappingWindow(viewModel);
            _mappingWindow.Closed += (_, _) => _mappingWindow = null;
            _mappingWindow.Show(this);
        }
    }

    /// <summary>
    /// Shows the version, the license and a link to the project.
    /// </summary>
    private void OnAboutClick(object sender, RoutedEventArgs e)
    {
        new AboutWindow().ShowDialog(this);
    }

    /// <summary>
    /// Opens the settings window, or brings it to the front if it is open already.
    /// </summary>
    private void OnOptionsClick(object sender, RoutedEventArgs e)
    {
        if (_settingsWindow != null)
        {
            _settingsWindow.Activate();
            return;
        }

        if (DataContext is not MainWindowViewModel viewModel)
            return;

        _settingsWindow = new SettingsWindow(viewModel);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show(this);
    }

    /// <summary>
    /// Ends the app, also when closing the window only minimizes it.
    /// </summary>
    private void OnExitClick(object sender, RoutedEventArgs e)
    {
        (AvaloniaApplication.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
    }

    /// <summary>
    /// Keeps the set of selected rows up to date.
    /// </summary>
    /// <param name="sender">The sensor tree.</param>
    /// <param name="e">The selection change.</param>
    private void OnTreeSelectionChanged(object sender, TreeDataGridSelectionChangedEventArgs e)
    {
        _selectedNodes.ExceptWith(e.DeselectedItems.OfType<SensorTreeNodeViewModel>());
        _selectedNodes.UnionWith(e.SelectedItems.OfType<SensorTreeNodeViewModel>());
    }

    /// <summary>
    /// Hides the selected sensors when Delete is pressed.
    /// </summary>
    /// <param name="sender">The sensor tree.</param>
    /// <param name="e">The key event.</param>
    private void OnTreeKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F2)
        {
            RenameSelected();
            e.Handled = true;
        }
        else if (e.Key == Key.Delete)
        {
            SetSelectedHidden(true);
            e.Handled = true;
        }
    }

    /// <summary>
    /// Expands everything below the clicked node, or collapses it if it is fully expanded.
    /// </summary>
    /// <param name="sender">The button in the row.</param>
    /// <param name="e">The click event.</param>
    private void OnToggleAllClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: SensorTreeNodeViewModel node })
        {
            node.ToggleExpandedRecursive();
        }
    }

    /// <summary>
    /// Expands everything below the selected nodes.
    /// </summary>
    /// <param name="sender">The menu item.</param>
    /// <param name="e">The click event.</param>
    private void OnExpandAllClick(object sender, RoutedEventArgs e)
    {
        foreach (SensorTreeNodeViewModel node in _selectedNodes.ToList())
        {
            node.SetExpandedRecursive(true);
        }
    }

    /// <summary>
    /// Collapses everything below the selected nodes.
    /// </summary>
    /// <param name="sender">The menu item.</param>
    /// <param name="e">The click event.</param>
    private void OnCollapseAllClick(object sender, RoutedEventArgs e)
    {
        foreach (SensorTreeNodeViewModel node in _selectedNodes.ToList())
        {
            node.SetExpandedRecursive(false);
        }
    }

    /// <summary>
    /// Fills the menu of a toolbar button with choices. Opening the menu marks the current choice, and a click chooses one.
    /// </summary>
    /// <param name="button">The button.</param>
    /// <param name="choices">The choices, shown by their names.</param>
    /// <param name="current">Gets the current choice.</param>
    /// <param name="choose">Chooses a choice.</param>
    private static void SetUpChoices<T>(DropDownButton button, IEnumerable<T> choices, Func<T> current, Action<T> choose)
    {
        // The menu shows the items it has when it opens first, so they are added beforehand.
        MenuFlyout menu = (MenuFlyout)button.Flyout;

        foreach (T choice in choices)
        {
            MenuItem item = new() { Header = choice.ToString(), Tag = choice, ToggleType = MenuItemToggleType.Radio };
            item.Click += (_, _) => choose(choice);
            menu.Items.Add(item);
        }

        menu.Opening += (_, _) =>
        {
            foreach (MenuItem item in menu.Items.OfType<MenuItem>())
                item.IsChecked = Equals(item.Tag, current());
        };
    }

    /// <summary>
    /// Expands the whole tree if any node is collapsed, otherwise collapses it.
    /// </summary>
    /// <param name="sender">The button.</param>
    /// <param name="e">The click event.</param>
    private void OnToggleTreeClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
            viewModel.ToggleTreeExpanded();
    }

    /// <summary>
    /// Resets the minimum, maximum and average values of all sensors.
    /// </summary>
    /// <param name="sender">The button.</param>
    /// <param name="e">The click event.</param>
    private void OnResetValuesClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
            viewModel.ResetValues();
    }

    /// <summary>
    /// Installs or updates PawnIO.
    /// </summary>
    /// <param name="sender">The button.</param>
    /// <param name="e">The click event.</param>
    private void OnInstallPawnIoClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
            viewModel.InstallPawnIo();
    }

    /// <summary>
    /// Opens all hardware again.
    /// </summary>
    /// <param name="sender">The button.</param>
    /// <param name="e">The click event.</param>
    private void OnResetHardwareClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
            viewModel.ResetHardware();
    }

    /// <summary>
    /// Sorts the sensors below one row by the clicked column.
    /// </summary>
    /// <param name="sender">The caption button.</param>
    /// <param name="e">The click event.</param>
    private void OnColumnCaptionClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel && sender is Button { DataContext: SensorTreeNodeViewModel node, Tag: string column })
        {
            viewModel.ToggleGroupSort(node, column);
        }
    }

    /// <summary>
    /// Renames the selected sensor or hardware.
    /// </summary>
    /// <param name="sender">The menu item.</param>
    /// <param name="e">The click event.</param>
    private void OnRenameClick(object sender, RoutedEventArgs e)
    {
        RenameSelected();
    }

    /// <summary>
    /// Asks for a new name of the selected sensor or hardware.
    /// </summary>
    private async void RenameSelected()
    {
        if (DataContext is MainWindowViewModel viewModel && MainWindowViewModel.CanRename(viewModel.SelectedNode))
        {
            SensorTreeNodeViewModel node = viewModel.SelectedNode;
            string name = await new RenameWindow(node.Name).ShowDialog<string>(this);

            if (name != null)
            {
                viewModel.Rename(node, name);
            }
        }
    }

    /// <summary>
    /// Asks for the numbers that correct the reading of the selected sensor.
    /// </summary>
    /// <param name="sender">The menu item.</param>
    /// <param name="e">The click event.</param>
    private async void OnCorrectClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel { SelectedNode: { Snapshot.Parameters: { } parameters } node } viewModel &&
            await new CorrectionWindow(node.Name, parameters).ShowDialog<IReadOnlyList<float>>(this) is { } values)
        {
            viewModel.Correct(node, values);
        }
    }

    /// <summary>
    /// Hands the duty cycle of the selected fan or pump back to the hardware.
    /// </summary>
    /// <param name="sender">The menu item.</param>
    /// <param name="e">The click event.</param>
    private void OnControlAutomaticClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel && MainWindowViewModel.GetControl(viewModel.SelectedNode) is { } sensor)
            viewModel.SetDutyCycle(sensor, null);
    }

    /// <summary>
    /// Warns of the risk and asks for a fixed duty cycle of the selected fan or pump. An invalid entry is asked again.
    /// </summary>
    /// <param name="sender">The menu item.</param>
    /// <param name="e">The click event.</param>
    private async void OnControlSetClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel || MainWindowViewModel.GetControl(viewModel.SelectedNode) is not { Control: { } control } sensor)
            return;

        // Starts with the duty cycle in use, rounded up, so confirming unchanged does not slow the fan down. A fan that
        // stands still starts with an empty box, so confirming does not keep it stopped.
        float current = MathF.Ceiling(control.FixedValue ?? sensor.Value ?? 0);
        string text = current > 0 ? current.ToString("0", CultureInfo.CurrentCulture) : string.Empty;

        // The control tells its own name when it differs from the row, since it decides which fan changes.
        string name = viewModel.SelectedNode.Name;
        string title = LanguageResources.ControlTitle + ": " + (string.Equals(name, sensor.DefaultName, StringComparison.OrdinalIgnoreCase) ? name : name + " (" + sensor.DefaultName + ")");
        string message = LanguageResources.ControlWarning;

        while ((text = await new RenameWindow(text, title, string.Empty, message).ShowDialog<string>(this)) != null)
        {
            if (int.TryParse(text, NumberStyles.None, CultureInfo.CurrentCulture, out int value) && value >= control.Min && value <= control.Max)
            {
                viewModel.SetDutyCycle(sensor, value);
                return;
            }

            message = string.Format(CultureInfo.CurrentCulture, LanguageResources.ControlInvalid, control.Min, control.Max);
        }
    }

    /// <summary>
    /// Asks for the limit above which the selected sensor raises a warning.
    /// </summary>
    /// <param name="sender">The menu item.</param>
    /// <param name="e">The click event.</param>
    private async void OnLimitClick(object sender, RoutedEventArgs e)
    {
        await AskLimitAsync(false);
    }

    /// <summary>
    /// Asks for the limit below which the selected sensor raises a warning.
    /// </summary>
    /// <param name="sender">The menu item.</param>
    /// <param name="e">The click event.</param>
    private async void OnLowLimitClick(object sender, RoutedEventArgs e)
    {
        await AskLimitAsync(true);
    }

    /// <summary>
    /// Asks for a limit of the selected sensor. An entry that is not a number is asked again.
    /// </summary>
    /// <param name="low">True for the limit below which the sensor warns, false for the one above which it warns.</param>
    private async Task AskLimitAsync(bool low)
    {
        if (DataContext is MainWindowViewModel viewModel && MainWindowViewModel.CanSetLimit(viewModel.SelectedNode))
        {
            SensorTreeNodeViewModel node = viewModel.SelectedNode;
            string text = viewModel.GetLimitText(node, low);
            string title = (low ? LanguageResources.LimitLowTitle : LanguageResources.LimitTitle) + ": " + node.Name;

            string message = null;
            while ((text = await new RenameWindow(text, title, LanguageResources.LimitNone, message).ShowDialog<string>(this)) != null &&
                   !viewModel.SetLimit(node, text, low))
            {
                message = LanguageResources.LimitInvalid;
            }
        }
    }

    /// <summary>
    /// Shows in the context menu which limits the hardware of the selected sensor reports and whether the sensor warns
    /// at them, and whether the selected sensors are in the tooltip of the notification area icon. Sensors whose
    /// hardware reports no limits do not show the limit item.
    /// </summary>
    /// <param name="sender">The context menu.</param>
    /// <param name="e">The opening event.</param>
    private void OnTreeContextMenuOpening(object sender, CancelEventArgs e)
    {
        if (sender is not ContextMenu menu || DataContext is not MainWindowViewModel viewModel)
            return;

        if (menu.Items.OfType<MenuItem>().FirstOrDefault(item => item.Name == "AutomaticLimitItem") is { } automaticItem)
        {
            string limits = MainWindowViewModel.GetAutomaticLimitText(viewModel.SelectedNode);

            // The item names no sensor, so it is offered only when one row is selected.
            automaticItem.IsVisible = limits != null && _selectedNodes.Count <= 1;
            automaticItem.Header = string.Format(CultureInfo.CurrentCulture, LanguageResources.LimitAutomaticFormat, limits);
            automaticItem.IsChecked = viewModel.IsAutomaticLimitOn(viewModel.SelectedNode);
            automaticItem.IsEnabled = viewModel.IsAutomaticLimitEnabled;
        }

        // Renaming and limits work on one row; limits only on sensors that measure something a limit makes sense for.
        bool single = _selectedNodes.Count <= 1;
        SensorControl control = single ? MainWindowViewModel.GetControl(viewModel.SelectedNode)?.Control : null;
        foreach (MenuItem item in menu.Items.OfType<MenuItem>())
        {
            if (item.Name == "RenameItem")
                item.IsEnabled = single && MainWindowViewModel.CanRename(viewModel.SelectedNode);
            else if (item.Name == "CorrectItem")
                item.IsVisible = single && viewModel.SelectedNode?.Snapshot.Parameters != null;
            else if (item.Name is "ControlAutomaticItem" or "ControlSetItem")
            {
                item.IsVisible = control != null;
                item.IsChecked = control != null && control.FixedValue.HasValue == (item.Name == "ControlSetItem");
            }
            else if (item.Name is "LimitItem" or "LowLimitItem")
                item.IsEnabled = single && MainWindowViewModel.CanSetLimit(viewModel.SelectedNode);
        }

        // Show brings back sensors the user hid; sensors that are hidden by default stay hidden.
        if (menu.Items.OfType<MenuItem>().FirstOrDefault(item => item.Name == "ShowItem") is { } showItem)
            showItem.IsEnabled = viewModel.IsAnyHidden(_selectedNodes);

        if (menu.Items.OfType<MenuItem>().FirstOrDefault(item => item.Name == "TrayTooltipItem") is { } trayItem)
        {
            // Offered for sensors only, since all sensors of a device would not fit in the tooltip.
            trayItem.IsVisible = _selectedNodes.Count > 0 && _selectedNodes.All(node => node.Kind == SensorTreeNodeKind.Sensor);
            trayItem.IsChecked = viewModel.IsInTrayTooltip(_selectedNodes);
            trayItem.IsEnabled = viewModel.IsTrayIconEnabled;
        }
    }

    /// <summary>
    /// Adds the selected sensors to the tooltip of the notification area icon, or removes them if all are in it.
    /// </summary>
    /// <param name="sender">The menu item.</param>
    /// <param name="e">The click event.</param>
    private void OnTrayTooltipClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
            viewModel.SetInTrayTooltip(_selectedNodes, !viewModel.IsInTrayTooltip(_selectedNodes));
    }

    /// <summary>
    /// Switches the warnings at the limits of its hardware on or off for the selected sensor.
    /// </summary>
    /// <param name="sender">The menu item.</param>
    /// <param name="e">The click event.</param>
    private void OnAutomaticLimitClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
            viewModel.SetAutomaticLimit(viewModel.SelectedNode, !viewModel.IsAutomaticLimitOn(viewModel.SelectedNode));
    }

    /// <summary>
    /// Hides the selected sensors.
    /// </summary>
    /// <param name="sender">The menu item.</param>
    /// <param name="e">The click event.</param>
    private void OnHideClick(object sender, RoutedEventArgs e)
    {
        SetSelectedHidden(true);
    }

    /// <summary>
    /// Pins the selected sensors to the dashboard.
    /// </summary>
    private void OnPinClick(object sender, RoutedEventArgs e)
    {
        (DataContext as MainWindowViewModel)?.SetPinned(_selectedNodes, true);
    }

    /// <summary>
    /// Removes the selected sensors from the dashboard.
    /// </summary>
    private void OnUnpinClick(object sender, RoutedEventArgs e)
    {
        (DataContext as MainWindowViewModel)?.SetPinned(_selectedNodes, false);
    }

    /// <summary>
    /// Removes a tile from the dashboard.
    /// </summary>
    private void OnUnpinTileClick(object sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is DashboardTileViewModel tile)
        {
            (DataContext as MainWindowViewModel)?.SetPinned([tile.Identifier], false);
        }
    }

    /// <summary>
    /// The drag format of a dashboard tile, which only moves within this program.
    /// </summary>
    private static readonly DataFormat<DashboardTileViewModel> TileFormat = DataFormat.CreateInProcessFormat<DashboardTileViewModel>("LibreHardwareMonitor.DashboardTile");

    /// <summary>
    /// The tile being dragged and the point where the pointer took it, for the picture that follows the pointer.
    /// </summary>
    private Control _draggedTile;

    private Point _dragOffset;

    /// <summary>
    /// Starts dragging a dashboard tile with the left mouse button.
    /// </summary>
    private async void OnTilePointerPressed(object sender, PointerPressedEventArgs e)
    {
        if (sender is not Control { DataContext: DashboardTileViewModel tile } control || !e.GetCurrentPoint(control).Properties.IsLeftButtonPressed)
            return;

        _draggedTile = control;
        _dragOffset = e.GetPosition(control);

        DataTransfer data = new();
        data.Add(DataTransferItem.Create(TileFormat, tile));

        try
        {
            await DragDrop.DoDragDropAsync(e, data, DragDropEffects.Move);
        }
        finally
        {
            control.Opacity = 1;
            _draggedTile = null;

            if (this.FindControl<Border>("DragGhost") is { Child: Image image } ghost)
            {
                ghost.IsVisible = false;
                (image.Source as IDisposable)?.Dispose();
                image.Source = null;
            }
        }
    }

    /// <summary>
    /// Allows dropping only dashboard tiles, and moves the picture of the dragged tile with the pointer.
    /// </summary>
    private void OnDashboardDragOver(object sender, DragEventArgs e)
    {
        e.DragEffects = e.DataTransfer.Contains(TileFormat) ? DragDropEffects.Move : DragDropEffects.None;

        if (_draggedTile == null || this.FindControl<Border>("DragGhost") is not { Child: Image image } ghost)
            return;

        // The picture is taken at the first move, so a click on a tile shows nothing. The tile stays dimmed in its place.
        if (image.Source == null)
        {
            double scaling = TopLevel.GetTopLevel(_draggedTile)?.RenderScaling ?? 1;
            RenderTargetBitmap picture = new(PixelSize.FromSize(_draggedTile.Bounds.Size, scaling), new Vector(96 * scaling, 96 * scaling));
            picture.Render(_draggedTile);
            image.Source = picture;
            _draggedTile.Opacity = 0.4;
        }

        Point position = e.GetPosition(this.FindControl<Canvas>("DragLayer"));
        Canvas.SetLeft(ghost, position.X - _dragOffset.X);
        Canvas.SetTop(ghost, position.Y - _dragOffset.Y);
        ghost.IsVisible = true;
    }

    /// <summary>
    /// Hides the picture of the dragged tile when the pointer leaves the dashboard. Moving from one element of the
    /// dashboard to another raises this event too, so the position decides.
    /// </summary>
    private void OnDashboardDragLeave(object sender, DragEventArgs e)
    {
        if (sender is Control dashboard && !new Rect(dashboard.Bounds.Size).Contains(e.GetPosition(dashboard)) &&
            this.FindControl<Border>("DragGhost") is { } ghost)
        {
            ghost.IsVisible = false;
        }
    }

    /// <summary>
    /// Moves a dropped tile next to the tile below the pointer, or to the end of the category below it.
    /// </summary>
    private void OnDashboardDrop(object sender, DragEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel || e.DataTransfer.TryGetValue(TileFormat) is not { } tile)
            return;

        for (Visual visual = e.Source as Visual; visual != null; visual = visual.GetVisualParent())
        {
            if (visual is Border { DataContext: DashboardTileViewModel target } border && border.Classes.Contains("tile"))
            {
                viewModel.MoveTile(tile, target.Category, target, e.GetPosition(border).X > border.Bounds.Width / 2);
                return;
            }

            if (visual is Control { DataContext: DashboardSectionViewModel section })
            {
                viewModel.MoveTile(tile, section.Name);
                return;
            }
        }
    }

    /// <summary>
    /// Fills the move menu of a tile with the categories it can move to.
    /// </summary>
    private void OnTileMenuOpening(object sender, System.ComponentModel.CancelEventArgs e)
    {
        if (sender is not ContextMenu { DataContext: DashboardTileViewModel tile } menu || DataContext is not MainWindowViewModel viewModel)
            return;

        MenuItem moveMenu = menu.Items.OfType<MenuItem>().First();
        moveMenu.ItemsSource = viewModel.Sections.Select(section =>
        {
            MenuItem item = new() { Header = section.Title, IsEnabled = section.Name != tile.Category };
            item.Click += (_, _) => viewModel.MoveTile(tile, section.Name);
            return item;
        }).ToList();
        moveMenu.IsVisible = viewModel.Sections.Count > 1;
    }

    /// <summary>
    /// Asks for the name of a new dashboard category and adds it.
    /// </summary>
    private async void OnAddCategoryClick(object sender, RoutedEventArgs e)
    {
        string name = await new RenameWindow(string.Empty, LanguageResources.DashboardCategoryName, string.Empty).ShowDialog<string>(this);
        (DataContext as MainWindowViewModel)?.AddCategory(name);
    }

    /// <summary>
    /// Asks for a new name of a dashboard category.
    /// </summary>
    private async void OnRenameCategoryClick(object sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is not DashboardSectionViewModel section)
            return;

        string name = await new RenameWindow(section.Name, LanguageResources.DashboardCategoryName, string.Empty).ShowDialog<string>(this);
        (DataContext as MainWindowViewModel)?.RenameCategory(section.Name, name);
    }

    /// <summary>
    /// Moves a dashboard category up or down by the offset in the tag of the menu item.
    /// </summary>
    private void OnMoveCategoryClick(object sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: DashboardSectionViewModel section, Tag: string offset })
            (DataContext as MainWindowViewModel)?.MoveCategory(section.Name, int.Parse(offset, System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Removes a dashboard category and keeps its tiles without category.
    /// </summary>
    private void OnRemoveCategoryClick(object sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is DashboardSectionViewModel section)
            (DataContext as MainWindowViewModel)?.RemoveCategory(section.Name);
    }

    /// <summary>
    /// Shows the selected sensors again.
    /// </summary>
    /// <param name="sender">The menu item.</param>
    /// <param name="e">The click event.</param>
    private void OnShowClick(object sender, RoutedEventArgs e)
    {
        SetSelectedHidden(false);
    }

    /// <summary>
    /// Hides or shows the selected sensors.
    /// </summary>
    /// <param name="isHidden">True to hide the sensors, false to show them again.</param>
    private void SetSelectedHidden(bool isHidden)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.SetHidden(_selectedNodes, isHidden);
        }
    }
}
