// SPDX-License-Identifier: MPL-2.0

using System.Globalization;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using LibreHardwareMonitor.Avalonia.Monitoring.Models;
using LibreHardwareMonitor.Avalonia.Monitoring.Services;
using LibreHardwareMonitor.Avalonia.Mvvm.Services;
using LibreHardwareMonitor.Avalonia.Mvvm.ViewModels;
using LibreHardwareMonitor.Avalonia.UI.MockData;
using LibreHardwareMonitor.Avalonia.UI.Services;
using LibreHardwareMonitor.Avalonia.UI.Views;
using AvaloniaApplication = Avalonia.Application;
using LanguageResources = LibreHardwareMonitor.Avalonia.Localization.Resources.Resources;

namespace LibreHardwareMonitor.Avalonia.UI.Application;

/// <summary>
/// Creates the main window and starts sensor monitoring for the desktop application.
/// </summary>
public sealed partial class App : AvaloniaApplication
{
    /// <summary>
    /// Keeps the sensor monitor alive for the desktop application's lifetime.
    /// </summary>
    private SensorMonitor _monitor;
    private SensorWebServer _webServer;
    private SensorCsvLogger _logger;
    private GadgetWindow _gadget;
    private TrayIcon _trayIcon;
    private volatile SensorTreeSnapshot _lastSnapshot;
    private (bool Enabled, bool LocalOnly, int Port) _webServerConfiguration;
    private AppTheme _theme;
    private FluentTheme _classicTheme;
    private FluentTheme _goldenTimesTheme;

    /// <summary>
    /// Loads the application styles and resources.
    /// </summary>
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);

        if (Design.IsDesignMode)
        {
            Global.FontManager = MainWindowDesignData.FontService;

            RequestedThemeVariant = ThemeVariant.Dark;
        }
        else
        {
            Global.FontManager = new FontService();
        }
    }

    /// <summary>
    /// Switches between the Classic design, which follows the light or dark mode of the system, and the dark Golden Times design.
    /// </summary>
    /// <param name="viewModel">The main window state with the chosen design.</param>
    private void UpdateTheme(MainWindowViewModel viewModel)
    {
        AppTheme theme = viewModel.SelectedTheme.Theme;
        if (theme == _theme)
            return;

        // Fluent keeps the brushes it has built, so each design has its own instance of the theme, created once.
        _theme = theme;
        FluentTheme current = Styles.OfType<FluentTheme>().First();
        _classicTheme ??= current;
        Styles[Styles.IndexOf(current)] = theme == AppTheme.GoldenTimes
            ? _goldenTimesTheme ??= (FluentTheme)AvaloniaXamlLoader.Load(new Uri("avares://LibreHardwareMonitor.Avalonia.UI/Application/GoldenTimesTheme.axaml"))
            : _classicTheme;

        // Open popups and the rows of the tree look up their brushes again only when light and dark change.
        RequestedThemeVariant = ThemeVariant.Light;
        RequestedThemeVariant = theme == AppTheme.GoldenTimes ? ThemeVariant.Dark : ThemeVariant.Default;
    }

    /// <summary>
    /// Shows or removes the icon in the notification area to match the settings.
    /// </summary>
    /// <param name="viewModel">The main window state.</param>
    /// <param name="desktop">The application lifetime, to show the window and to exit.</param>
    private void UpdateTrayIcon(MainWindowViewModel viewModel, IClassicDesktopStyleApplicationLifetime desktop)
    {
        if (viewModel.IsTrayIconEnabled == (_trayIcon != null))
            return;

        if (_trayIcon != null)
        {
            TrayIcon.SetIcons(this, null);
            _trayIcon.Dispose();
            _trayIcon = null;

            // Without the icon a hidden window could not be reached anymore.
            (desktop.MainWindow as MainWindow)?.Restore();
            return;
        }

        NativeMenuItem showOrHide = new(LanguageResources.TrayShowHide);
        showOrHide.Click += (_, _) => (desktop.MainWindow as MainWindow)?.ShowOrHide();
        NativeMenuItem exit = new(LanguageResources.TrayExit);
        exit.Click += (_, _) => desktop.Shutdown();

        _trayIcon = new TrayIcon
        {
            Icon = (WindowIcon)Resources["LibreHardwareMonitorWindowIcon"],
            ToolTipText = viewModel.GetTrayText(),
            Menu = new NativeMenu { showOrHide, exit }
        };
        _trayIcon.Clicked += (_, _) => (desktop.MainWindow as MainWindow)?.Restore();
        TrayIcon.SetIcons(this, new TrayIcons { _trayIcon });
    }

    /// <summary>
    /// Shows or closes the gadget to match the settings.
    /// </summary>
    /// <param name="viewModel">The main window state.</param>
    private void UpdateGadget(MainWindowViewModel viewModel)
    {
        if (viewModel.IsGadgetVisible == (_gadget != null))
            return;

        if (_gadget != null)
        {
            _gadget.Close();
            _gadget = null;
            return;
        }

        _gadget = new GadgetWindow(viewModel);
        _gadget.Show();
    }

    /// <summary>
    /// Writes the pinned sensors to the CSV log while logging is on, and closes the log when it is turned off.
    /// </summary>
    /// <param name="viewModel">The main window state with the pinned sensors.</param>
    /// <param name="time">The time of the reading.</param>
    private void WriteLog(MainWindowViewModel viewModel, DateTime time)
    {
        // A new folder starts a new file there with the next reading.
        if (!viewModel.IsLoggingEnabled || _logger?.Folder !=viewModel.CurrentLogDirectory)
        {
            _logger?.Dispose();
            _logger = null;
            if (!viewModel.IsLoggingEnabled)
                return;
        }

        try
        {
            _logger ??= new SensorCsvLogger(viewModel.CurrentLogDirectory);
            _logger.Write(time, viewModel.GetPinnedReadings());
        }
        catch (IOException)
        {
            // A locked or full disk must not stop monitoring; the next reading tries again with a new file.
            _logger?.Dispose();
            _logger = null;
        }
        catch (UnauthorizedAccessException)
        {
            _logger?.Dispose();
            _logger = null;
        }
    }

    /// <summary>
    /// Starts, restarts or stops the web server to match the settings.
    /// </summary>
    /// <param name="viewModel">The main window state with the web server settings.</param>
    private void UpdateWebServer(MainWindowViewModel viewModel)
    {
        (bool Enabled, bool LocalOnly, int Port) wanted = (viewModel.IsWebServerEnabled, viewModel.IsWebServerLocalOnly, viewModel.WebServerPort);
        if (wanted == _webServerConfiguration)
            return;

        _webServerConfiguration = wanted;
        _webServer?.Dispose();
        _webServer = null;

        if (!wanted.Enabled)
        {
            viewModel.WebServerStatus = string.Empty;
            return;
        }

        try
        {
            _webServer = new SensorWebServer(wanted.Port, wanted.LocalOnly, _lastSnapshot);
            viewModel.WebServerStatus = _webServer.DataAddress;
        }
        catch (Exception exception)
        {
            viewModel.WebServerStatus = string.Format(CultureInfo.CurrentCulture, LanguageResources.WebServerFailedFormat, exception.Message);
        }
    }

    /// <summary>
    /// Creates the main window and connects live sensor updates.
    /// </summary>
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            MainWindowViewModel viewModel = new();
            string settingsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "LibreHardwareMonitor",
                "LibreHardwareMonitor.Avalonia.json");

            viewModel.ApplySettings(ViewSettings.Load(settingsPath));
            viewModel.SettingsChanged += () => viewModel.GetSettings().Save(settingsPath);
            viewModel.SettingsChanged += () => UpdateTheme(viewModel);
            UpdateTheme(viewModel);

            // Without PawnIO the CPU, motherboard and memory sensors stay empty without any other hint.
            viewModel.HardwareWarning = !PawnIo.PawnIo.IsInstalled
                ? LanguageResources.WarningPawnIoMissing
                : PawnIo.PawnIo.Version < new Version(2, 0, 0, 0)
                    ? LanguageResources.WarningPawnIoOutdated
                    : null;

            // The gadget and warning windows close with the main window instead of keeping the app running without it.
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;
            desktop.MainWindow = new MainWindow(viewModel);

            _monitor = new SensorMonitor(new JsonSettings(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "LibreHardwareMonitor",
                "LibreHardwareMonitor.Avalonia.Sensors.json")),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "LibreHardwareMonitor", "Boards"));
            viewModel.RenameRequested += _monitor.Rename;
            viewModel.ResetValuesRequested += _monitor.ResetValues;
            viewModel.ResetHardwareRequested += _monitor.ResetHardware;
            viewModel.ReportProvider = _monitor.CreateReportAsync;
            viewModel.SmartHistory = new SmartHistory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "LibreHardwareMonitor", "SmartHistory"));

            _monitor.SnapshotAvailable += snapshot => Dispatcher.UIThread.Post(() =>
            {
                viewModel.Apply(snapshot);
                WriteLog(viewModel, snapshot.Updated);

                if (_trayIcon != null)
                    _trayIcon.ToolTipText = viewModel.GetTrayText();
            });
            _monitor.SnapshotAvailable += snapshot =>
            {
                _lastSnapshot = snapshot;
                _webServer?.Update(snapshot);
            };
            // Warnings share one window while it is open.
            LimitWindow limitWindow = null;
            viewModel.LimitExceeded += message =>
            {
                if (limitWindow != null)
                {
                    limitWindow.Add(message);
                    return;
                }

                limitWindow = new LimitWindow(message);
                limitWindow.Closed += (_, _) => limitWindow = null;
                limitWindow.Show();
            };
            viewModel.SettingsChanged += () => UpdateWebServer(viewModel);
            UpdateWebServer(viewModel);
            viewModel.SettingsChanged += () => UpdateGadget(viewModel);
            UpdateGadget(viewModel);
            viewModel.SettingsChanged += () => UpdateTrayIcon(viewModel, desktop);
            UpdateTrayIcon(viewModel, desktop);
            _monitor.ErrorOccurred += message => Dispatcher.UIThread.Post(() => viewModel.ShowError(message));

            desktop.Exit += (_, _) =>
            {
                _monitor.Dispose();
                _webServer?.Dispose();
                _logger?.Dispose();
                viewModel.GetSettings().Save(settingsPath);
                _trayIcon?.Dispose();
            };

            _monitor.Start();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
