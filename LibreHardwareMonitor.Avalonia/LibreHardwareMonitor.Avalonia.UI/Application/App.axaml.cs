// SPDX-License-Identifier: MPL-2.0

using System.Globalization;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using BlackSharp.UI.Avalonia.Global;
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
    private (bool Enabled, bool LocalOnly, int Port, string UserName, string PasswordHash) _webServerConfiguration;
    private AppTheme _theme;
    private AppThemeMode _themeMode;
    private string _defaultFontFamily;
    private double _defaultFontSize;
    private Style _fontStyle;
    private (string Family, double Size) _font;
    private double _defaultControlFontSize;
    private FluentTheme _classicTheme;
    private FluentTheme _goldenTimesTheme;
    private ResourceDictionary _goldenTimesBrushes;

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

        _defaultFontFamily = Global.FontManager.GlobalFontFamily;
        _defaultFontSize = Global.FontManager.GlobalFontSize;
        _defaultControlFontSize = this.TryGetResource("ControlContentThemeFontSize", ThemeVariant.Default, out object controlSize) && controlSize is double value ? value : 14;
    }

    /// <summary>
    /// Switches between the Classic and the Golden Times design, each light, dark or like the system.
    /// </summary>
    /// <param name="viewModel">The main window state with the chosen design.</param>
    private void UpdateTheme(MainWindowViewModel viewModel)
    {
        AppTheme theme = viewModel.SelectedTheme.Theme;
        AppThemeMode mode = viewModel.SelectedThemeMode.Value;
        if (theme == _theme && mode == _themeMode)
            return;

        // Fluent keeps the brushes it has built, so each design has its own instance of the theme, created once.
        _theme = theme;
        _themeMode = mode;
        FluentTheme current = Styles.OfType<FluentTheme>().First();
        _classicTheme ??= current;
        Styles[Styles.IndexOf(current)] = theme == AppTheme.GoldenTimes
            ? _goldenTimesTheme ??= (FluentTheme)AvaloniaXamlLoader.Load(new Uri("avares://LibreHardwareMonitor.Avalonia.UI/Application/GoldenTimesTheme.axaml"))
            : _classicTheme;

        // Open popups and the rows of the tree look up their brushes again only when light and dark change.
        // Its brushes for light and dark must win over those of the theme, so they go into the app resources.
        _goldenTimesBrushes ??= (ResourceDictionary)AvaloniaXamlLoader.Load(new Uri("avares://LibreHardwareMonitor.Avalonia.UI/Application/GoldenTimesBrushes.axaml"));
        Resources.MergedDictionaries.Remove(_goldenTimesBrushes);
        if (theme == AppTheme.GoldenTimes)
            Resources.MergedDictionaries.Add(_goldenTimesBrushes);

        ThemeVariant variant = mode switch
        {
            AppThemeMode.Light => ThemeVariant.Light,
            AppThemeMode.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
        RequestedThemeVariant = variant == ThemeVariant.Light ? ThemeVariant.Dark : ThemeVariant.Light;
        RequestedThemeVariant = variant;
    }

    /// <summary>
    /// Installs or updates PawnIO. The hardware is closed meanwhile, so that no device holds the old driver open, and
    /// opened again afterwards, so that the sensors appear without a restart.
    /// </summary>
    /// <param name="viewModel">The main window state that shows the warning.</param>
    private async void InstallPawnIo(MainWindowViewModel viewModel)
    {
        viewModel.IsInstallingPawnIo = true;
        PawnIoInstallResult result = PawnIoInstallResult.Failed;
        try
        {
            if (_monitor != null)
                await Task.WhenAny(_monitor.CloseHardwareAsync(), Task.Delay(TimeSpan.FromSeconds(10)));

            if (OperatingSystem.IsWindows())
                result = await Task.Run(PawnIoInstaller.InstallAsync);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Any other failure of the setup counts as a failed install instead of ending the app.
        }
        finally
        {
            _monitor?.OpenHardware();
            viewModel.IsInstallingPawnIo = false;
        }

        // After a setup that asks for a restart, installing again would not help.
        if (result != PawnIoInstallResult.Failed)
            viewModel.PawnIoAction = null;

        viewModel.HardwareWarning = result switch
        {
            PawnIoInstallResult.Installed => null,
            PawnIoInstallResult.RestartNeeded => LanguageResources.WarningPawnIoRestart,
            _ => LanguageResources.WarningPawnIoInstallFailed
        };
    }

    /// <summary>
    /// Looks whether a newer version is due a minute after the start and then every ten minutes, so the interval also
    /// holds across restarts and sleep.
    /// </summary>
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static void StartUpdates(MainWindowViewModel viewModel, IClassicDesktopStyleApplicationLifetime desktop)
    {
        Task.Run(AppUpdater.DeleteLeftovers);
        viewModel.UpdateRequested += () => Update(viewModel, desktop);
        void UpdateWhenDue()
        {
            if (viewModel.IsAutoUpdateEnabled &&
                (viewModel.LastUpdateCheck is not { } last || last > DateTime.UtcNow ||
                 DateTime.UtcNow - last >= TimeSpan.FromHours(viewModel.UpdateIntervalHours)))
                Update(viewModel, desktop);
        }

        DispatcherTimer.RunOnce(UpdateWhenDue, TimeSpan.FromMinutes(1));
        DispatcherTimer.Run(() =>
        {
            UpdateWhenDue();
            return true;
        }, TimeSpan.FromMinutes(10));
    }

    /// <summary>
    /// Looks for a newer version and, if there is one, downloads it, checks it and ends the app so that the new version
    /// replaces it and starts again.
    /// </summary>
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static async void Update(MainWindowViewModel viewModel, IClassicDesktopStyleApplicationLifetime desktop)
    {
        if (viewModel.IsUpdating)
            return;

        viewModel.IsUpdating = true;
        viewModel.UpdateStatus = LanguageResources.UpdateChecking;
        try
        {
            // A failed look counts too, so that the app does not try again every ten minutes while offline.
            viewModel.LastUpdateCheck = DateTime.UtcNow;
            viewModel.SaveSettings();
            AppRelease release = await AppUpdater.FindNewerAsync(viewModel.IncludePreReleases);
            if (release is null)
            {
                viewModel.UpdateStatus = string.Format(CultureInfo.CurrentCulture, LanguageResources.UpdateUpToDateFormat, AppUpdater.CurrentVersion,
                    DateTime.Now.ToString("g", CultureInfo.CurrentCulture));
                return;
            }

            viewModel.UpdateStatus = string.Format(CultureInfo.CurrentCulture, LanguageResources.UpdateDownloadingFormat, release.Version);
            string exe = await Task.Run(() => AppUpdater.DownloadAsync(release));

            // The app comes back as it was: in the notification area or minimized if its window was not in view.
            bool minimized = desktop.MainWindow is not { IsVisible: true } window || window.WindowState == WindowState.Minimized;
            if (!await Task.Run(() => AppUpdater.StartApply(exe, minimized)))
                throw new IOException(string.Format(CultureInfo.CurrentCulture, LanguageResources.UpdateNotStartedFormat, release.Version));

            desktop.Shutdown();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Nothing the update meets may end the app, which keeps running as it is.
            viewModel.UpdateStatus = string.Format(CultureInfo.CurrentCulture, LanguageResources.UpdateFailedFormat, exception.Message);
        }
        finally
        {
            viewModel.IsUpdating = false;
        }
    }

    /// <summary>
    /// The text sizes of their own, such as headings, at the default font size, by resource key.
    /// </summary>
    private static readonly (string Key, double Size)[] ScaledFontSizes =
    [
        ("FontSizeDashboardValue", 26),
        ("FontSizeTitle", 22),
        ("FontSizePageHeading", 20),
        ("FontSizeHeading", 16),
        ("FontSizeCaption", 12),
        ("FontSizeHint", 11)
    ];

    /// <summary>
    /// Applies the chosen font family and size, or the defaults.
    /// </summary>
    /// <param name="viewModel">The main window state with the chosen font.</param>
    private void UpdateFont(MainWindowViewModel viewModel)
    {
        string family = viewModel.FontFamily ?? _defaultFontFamily;
        double size = viewModel.SelectedFontSize.Value > 0 ? viewModel.SelectedFontSize.Value : _defaultFontSize;

        if (Global.FontManager.GlobalFontFamily != family)
            Global.FontManager.GlobalFontFamily = family;

        if (Global.FontManager.GlobalFontSize != size)
            Global.FontManager.GlobalFontSize = size;

        // Headings and other text with a size of its own grow and shrink with the chosen size.
        foreach ((string key, double baseSize) in ScaledFontSizes)
            Resources[key] = baseSize * size / _defaultFontSize;

        // The settings change for many other reasons, and restyling every window each time would be visible.
        if ((viewModel.FontFamily, viewModel.SelectedFontSize.Value) == _font)
            return;

        _font = (viewModel.FontFamily, viewModel.SelectedFontSize.Value);

        // Buttons, boxes and other text inherit the font of their window. Check boxes and radio buttons take it from the
        // Fluent resources, their size in proportion to the rest. Without a choice everything keeps its own font.
        if (_fontStyle != null)
            Styles.Remove(_fontStyle);

        _fontStyle = null;
        Resources.Remove("ContentControlThemeFontFamily");
        Resources.Remove("ControlContentThemeFontSize");
        if (viewModel.FontFamily == null && viewModel.SelectedFontSize.Value <= 0)
            return;

        Resources["ContentControlThemeFontFamily"] = GlobalFontSettings.Current.FontFamily;
        Resources["ControlContentThemeFontSize"] = _defaultControlFontSize * size / _defaultFontSize;

        _fontStyle = new Style(selector => selector.Is<Window>());
        _fontStyle.Setters.Add(new Setter(TemplatedControl.FontFamilyProperty, GlobalFontSettings.Current.FontFamily));
        _fontStyle.Setters.Add(new Setter(TemplatedControl.FontSizeProperty, size));
        Styles.Add(_fontStyle);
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
            _logger.Interval = TimeSpan.FromSeconds(viewModel.SelectedLogInterval.Value);
            _logger.NewFilePerDay = viewModel.SelectedLogFile.Value;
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
        // Sign-in counts only with a user name and a password; until both are set, the server refuses every request.
        bool signIn = viewModel.IsWebServerSignInEnabled;
        (bool Enabled, bool LocalOnly, int Port, string UserName, string PasswordHash) wanted =
            (viewModel.IsWebServerEnabled, viewModel.IsWebServerLocalOnly, viewModel.WebServerPort,
             signIn ? viewModel.WebServerUserName : null, signIn ? viewModel.WebServerPasswordHash ?? string.Empty : null);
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
            _webServer = new SensorWebServer(wanted.Port, wanted.LocalOnly, _lastSnapshot, wanted.UserName, wanted.PasswordHash);
            viewModel.WebServerStatus = signIn && (string.IsNullOrEmpty(wanted.UserName) || string.IsNullOrEmpty(wanted.PasswordHash))
                                            ? LanguageResources.WebServerSignInIncomplete
                                            : _webServer.DataAddress;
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
        // Arabic, Persian, Hebrew and Urdu are read from right to left, so every window is mirrored for them.
        if (CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft)
        {
            Styles.Add(new Style(selector => selector.Is<Window>())
            {
                Setters = { new Setter(global::Avalonia.Visual.FlowDirectionProperty, global::Avalonia.Media.FlowDirection.RightToLeft) }
            });
        }

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            MainWindowViewModel viewModel = new();
            string settingsPath = ViewSettings.DefaultPath;

            viewModel.SetFontFamilies(Global.FontManager.GetSystemFontFamilies());
            viewModel.ApplySettings(ViewSettings.Load(settingsPath));
            viewModel.SettingsChanged += () => viewModel.GetSettings().Save(settingsPath);
            viewModel.SettingsChanged += () => UpdateTheme(viewModel);
            UpdateTheme(viewModel);
            viewModel.SettingsChanged += () => UpdateFont(viewModel);
            UpdateFont(viewModel);

            // Without PawnIO the CPU, motherboard and memory sensors stay empty without any other hint.
            viewModel.HardwareWarning = !LibreHardwareMonitor.KernelDriver.PawnIo.PawnIo.IsInstalled
                ? LanguageResources.WarningPawnIoMissing
                : LibreHardwareMonitor.KernelDriver.PawnIo.PawnIo.Version < new Version(2, 0)
                    ? LanguageResources.WarningPawnIoOutdated
                    : null;
            viewModel.PawnIoAction = viewModel.HardwareWarning is null
                ? null
                : LibreHardwareMonitor.KernelDriver.PawnIo.PawnIo.IsInstalled ? LanguageResources.PawnIoUpdate : LanguageResources.PawnIoInstall;
            viewModel.InstallPawnIoRequested += () => InstallPawnIo(viewModel);

            // The gadget and warning windows close with the main window instead of keeping the app running without it.
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;
            desktop.MainWindow = new MainWindow(viewModel, OperatingSystem.IsWindows() && desktop.Args?.Contains(AppUpdater.MinimizedArgument) == true);
            SingleInstance.OnShowRequested(() => Dispatcher.UIThread.Post(() => (desktop.MainWindow as MainWindow)?.Restore()));

            _monitor = new SensorMonitor(new JsonSettings(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "LibreHardwareMonitor",
                "LibreHardwareMonitor.Avalonia.Sensors.json")),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "LibreHardwareMonitor", "Boards"));
            _monitor.PollInterval = viewModel.SelectedPollInterval.Value;
            viewModel.SettingsChanged += () => _monitor.PollInterval = viewModel.SelectedPollInterval.Value;
            LibreHardwareMonitor.Hardware.Storage.StorageDevice.SmartUpdateCycleCount = (uint)viewModel.SelectedSmartInterval.Value;
            viewModel.SettingsChanged += () => LibreHardwareMonitor.Hardware.Storage.StorageDevice.SmartUpdateCycleCount = (uint)viewModel.SelectedSmartInterval.Value;
            _monitor.SetHardware(viewModel.DisabledHardware, viewModel.ExcludeUsbDrives);
            viewModel.SettingsChanged += () => _monitor.SetHardware(viewModel.DisabledHardware, viewModel.ExcludeUsbDrives);
            viewModel.RenameRequested += _monitor.Rename;
            viewModel.CorrectionRequested += _monitor.Correct;
            viewModel.DutyCycleRequested += _monitor.SetDutyCycle;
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

            if (OperatingSystem.IsWindows())
                StartUpdates(viewModel, desktop);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
