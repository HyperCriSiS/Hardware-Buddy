// SPDX-License-Identifier: MPL-2.0

using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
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

        if (Design.IsDesignMode)
        {
            DataContext = MainWindowDesignData.MainWindow;
        }
    }

    /// <summary>
    /// Initializes the window with live sensor presentation state.
    /// </summary>
    /// <param name="viewModel">The sensor tree and status to display.</param>
    public MainWindow(MainWindowViewModel viewModel) : this()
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
        SetUpChoices(this.FindControl<DropDownButton>("SortButton"), viewModel.SortOrders, () => viewModel.SelectedSortOrder, choice => viewModel.SelectedSortOrder = choice);

        // Minimizing after the window opened also hides it to the notification area when that option is on. Showing the
        // window from there raises Opened again, so only the first opening minimizes it.
        if (viewModel.StartMinimized)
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
            ReportWindow report = new(await provider());

            // The window may have gone to the notification area while the report was built; the report then comes with it.
            if (IsVisible)
                report.Show(this);
            else
                _hiddenWindows = [.. _hiddenWindows, report];
        }
    }

    /// <summary>
    /// Shows whether Windows starts the app, read again each time the options open, because only the scheduled task
    /// keeps that choice.
    /// </summary>
    private void OnStartWithWindowsLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox box && OperatingSystem.IsWindows())
        {
            box.IsChecked = StartupTask.IsEnabled;
        }
    }

    /// <summary>
    /// Creates or removes the scheduled task that starts the app with Windows, and shows what is in place afterwards.
    /// </summary>
    private void OnStartWithWindowsClick(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox box && OperatingSystem.IsWindows())
        {
            StartupTask.IsEnabled = box.IsChecked == true;
            box.IsChecked = StartupTask.IsEnabled;
        }
    }

    /// <summary>
    /// Opens the folder with the CSV logs in the file manager.
    /// </summary>
    private void OnOpenLogFolderClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
            return;

        try
        {
            Directory.CreateDirectory(viewModel.CurrentLogDirectory);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(viewModel.CurrentLogDirectory) { UseShellExecute = true });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A chosen folder on a removed drive cannot be opened; logging tries it again with every reading.
        }
    }

    /// <summary>
    /// Lets the user choose the folder for the CSV logs.
    /// </summary>
    private async void OnChooseLogFolderClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
            return;

        IReadOnlyList<IStorageFolder> folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = LanguageResources.LoggingChooseFolder,
            SuggestedStartLocation = await StorageProvider.TryGetFolderFromPathAsync(viewModel.CurrentLogDirectory)
        });

        if (folders.Count > 0 && folders[0].TryGetLocalPath() is { } path)
        {
            viewModel.LogDirectory = path;
        }
    }

    /// <summary>
    /// Writes the CSV logs to the default folder again.
    /// </summary>
    private void OnDefaultLogFolderClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.LogDirectory = null;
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
        if (DataContext is MainWindowViewModel viewModel)
        {
            new SensorMappingWindow(viewModel).Show(this);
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
    /// Opens the list of the sensors in the tooltip of the notification area icon.
    /// </summary>
    private void OnTrayTooltipListClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
            new TrayTooltipWindow(viewModel).ShowDialog(this);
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

            do
            {
                text = await new RenameWindow(text, title, LanguageResources.LimitNone).ShowDialog<string>(this);
            }
            while (text != null && !viewModel.SetLimit(node, text, low));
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
