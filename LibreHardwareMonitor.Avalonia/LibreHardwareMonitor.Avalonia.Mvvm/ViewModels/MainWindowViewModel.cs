// SPDX-License-Identifier: MPL-2.0

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using LibreHardwareMonitor.Avalonia.Localization.Services;
using LibreHardwareMonitor.Avalonia.Monitoring.Models;
using LibreHardwareMonitor.Avalonia.Monitoring.Services;
using LibreHardwareMonitor.Avalonia.Mvvm.Services;
using LibreHardwareMonitor.Hardware;
using LanguageResources = LibreHardwareMonitor.Avalonia.Localization.Resources.Resources;

namespace LibreHardwareMonitor.Avalonia.Mvvm.ViewModels;

/// <summary>
/// Holds the current sensor tree and monitoring status for the main window.
/// </summary>
public sealed class MainWindowViewModel : ObservableObject
{
    /// <summary>
    /// Keeps one tree per grouping, so expanded nodes are preserved when switching.
    /// </summary>
    private readonly Dictionary<SensorGrouping, ObservableCollection<SensorTreeNodeViewModel>> _trees = new();

    private SensorTreeSnapshot _snapshot;
    private SensorGroupingOption _selectedGrouping;
    private SensorTreeNodeViewModel _selectedNode;
    private IReadOnlyList<DetailViewModel> _details = [];
    private IReadOnlyList<SummaryCardViewModel> _summaries = [];
    private string _smartIdentifier;
    private SmartVerdictViewModel _smartVerdict;
    private string _driveWarning;
    private bool _hasMemoryDetails;
    private readonly Dictionary<string, (IReadOnlyDictionary<string, string> Properties, IReadOnlyList<SmartHistoryEntry> History, SmartVerdictViewModel Verdict)> _drives = new();
    private readonly Dictionary<string, string> _warnedDrives = new();
    private bool _isDetailsVisible;
    private readonly Dictionary<string, Queue<float>> _histories = new();
    private IReadOnlyList<float> _selectedHistory = [];
    private string _selectedHistoryRange = string.Empty;
    private bool _isWebServerEnabled;
    private bool _isLoggingEnabled;
    private string _logDirectory;
    private bool _isGadgetVisible;
    private bool _isTrayIconEnabled = true;
    private readonly List<string> _trayTooltipSensors = new();
    private bool _isMinimizeToTray;
    private bool _isMinimizeOnClose;
    private bool _startMinimized;
    private bool _isAutoUpdateEnabled;
    private bool _includePreReleases;
    private Choice<int> _selectedUpdateInterval = null!;
    private int _customUpdateInterval = 24;
    private string _updateStatus;
    private bool _isUpdating;
    private readonly List<string> _categories = [];
    private StartViewOption _selectedStartView = null!;
    private ThemeOption _selectedTheme = null!;
    private Choice<AppThemeMode> _selectedThemeMode = null!;
    private bool _excludeUsbDrives;
    private Choice<double> _selectedFontSize = null!;
    private Choice<int> _selectedPollInterval = null!;
    private Choice<string> _selectedLanguage = null!;
    private string _startLanguage;
    private Choice<int> _selectedLogInterval = null!;
    private Choice<bool> _selectedLogFile = null!;
    private Choice<int> _selectedHistoryWindow = null!;
    private Choice<int> _selectedSmartInterval = null!;
    private string _fontFamily;
    private IReadOnlyList<Choice<string>> _fontFamilies = [new(null, LanguageResources.FontDefault)];
    private bool _isWebServerLocalOnly = true;
    private int _webServerPort = 8085;
    private bool _isWebServerSignInEnabled;
    private string _webServerUserName = string.Empty;
    private string _webServerPasswordHash;
    private string _webServerStatus = string.Empty;
    private bool _isDashboardVisible;
    private string _filterText = string.Empty;
    private readonly HashSet<string> _hiddenSensors = new();
    private bool _showHidden;
    private readonly Dictionary<string, SensorSortOrder> _groupSortOrders = new();
    private bool _isSortedByName;
    private string _status = LanguageResources.StatusSearching;
    private bool _isLoading = true;
    private string _hardwareWarning;
    private string _pawnIoAction;
    private bool _isInstallingPawnIo;
    private string _limitWarning;
    private readonly Dictionary<string, float> _limits = new();
    private readonly Dictionary<string, float> _lowLimits = new();
    private bool _isAutomaticLimitEnabled = true;
    private readonly HashSet<string> _automaticLimitsOff = new();
    // The sensors that warned and are not yet clearly back within their limits: true above the upper limit, false
    // below the lower limit.
    private readonly Dictionary<string, bool> _outsideLimit = new();
    private readonly Dictionary<string, bool> _expandedNodes = new();
    private bool _isAnyCollapsed;

    /// <summary>
    /// Initializes the main window with sensors grouped by hardware.
    /// </summary>
    public MainWindowViewModel()
    {
        foreach (SensorGroupingOption option in Groupings)
        {
            _trees.Add(option.Grouping, new ObservableCollection<SensorTreeNodeViewModel>());
        }

        _selectedGrouping = Groupings[0];
        _selectedStartView = StartViews[0];
        _selectedTheme = Themes[0];
        _selectedThemeMode = ThemeModes[0];
        _selectedLanguage = Languages[0];
        HardwareGroups =
        [
            new(HardwareGroup.Motherboard, LanguageResources.HardwareMotherboard, OnHardwareChanged),
            new(HardwareGroup.Cpu, LanguageResources.HardwareCpu, OnHardwareChanged),
            new(HardwareGroup.Memory, LanguageResources.HardwareMemory, OnHardwareChanged),
            new(HardwareGroup.Gpu, LanguageResources.HardwareGpu, OnHardwareChanged),
            new(HardwareGroup.Storage, LanguageResources.HardwareStorage, OnHardwareChanged),
            new(HardwareGroup.Network, LanguageResources.HardwareNetwork, OnHardwareChanged),
            new(HardwareGroup.Controller, LanguageResources.HardwareController, OnHardwareChanged),
            new(HardwareGroup.Psu, LanguageResources.HardwarePsu, OnHardwareChanged),
            new(HardwareGroup.Battery, LanguageResources.HardwareBattery, OnHardwareChanged),
            new(HardwareGroup.PowerMonitor, LanguageResources.HardwarePowerMonitor, OnHardwareChanged)
        ];
        _selectedFontSize = FontSizes[0];
        _selectedPollInterval = PollIntervals[1];
        _selectedLogInterval = LogIntervals[0];
        _selectedLogFile = LogFiles[0];
        _selectedUpdateInterval = UpdateIntervals[2];
        _selectedHistoryWindow = HistoryWindows[1];
        _selectedSmartInterval = SmartIntervals[0];
    }

    /// <summary>
    /// Occurs when the user renames a sensor or hardware. The arguments are the identifier and the new name,
    /// which is empty to restore the default name.
    /// </summary>
    public event Action<string, string> RenameRequested;

    /// <summary>
    /// Occurs when the user corrects the reading of a sensor. The arguments are the identifier and the values of its
    /// parameters.
    /// </summary>
    public event Action<string, IReadOnlyList<float>> CorrectionRequested;

    /// <summary>
    /// Occurs when the user fixes the duty cycle of a fan or pump. The arguments are the identifier and the duty cycle in
    /// percent, or null to hand it back to the hardware.
    /// </summary>
    public event Action<string, float?> DutyCycleRequested;

    /// <summary>
    /// Occurs when the user resets the minimum, maximum and average values of all sensors.
    /// </summary>
    public event Action ResetValuesRequested;

    /// <summary>
    /// Occurs when the user asks to open all hardware again.
    /// </summary>
    public event Action ResetHardwareRequested;

    /// <summary>
    /// Occurs when the user asks to install or update PawnIO.
    /// </summary>
    public event Action InstallPawnIoRequested;

    /// <summary>
    /// Occurs when the user asks to look for a newer version now.
    /// </summary>
    public event Action UpdateRequested;

    /// <summary>
    /// Resets the minimum, maximum and average values of all sensors.
    /// </summary>
    public void ResetValues()
    {
        ResetValuesRequested?.Invoke();
    }

    /// <summary>
    /// Opens all hardware again, for example after a device was connected.
    /// </summary>
    public void ResetHardware()
    {
        ResetHardwareRequested?.Invoke();
    }

    /// <summary>
    /// Installs or updates PawnIO.
    /// </summary>
    public void InstallPawnIo()
    {
        InstallPawnIoRequested?.Invoke();
    }

    /// <summary>
    /// Looks for a newer version now and installs it if there is one.
    /// </summary>
    public void Update()
    {
        UpdateRequested?.Invoke();
    }

    /// <summary>
    /// Expands or collapses the whole tree.
    /// </summary>
    /// <param name="isExpanded">True to expand, false to collapse.</param>
    public void SetTreeExpanded(bool isExpanded)
    {
        foreach (SensorTreeNodeViewModel node in Hardware)
        {
            node.SetExpandedRecursive(isExpanded);
        }

        UpdateIsAnyCollapsed();
    }

    /// <summary>
    /// Expands the whole tree if any node is collapsed, otherwise collapses it.
    /// </summary>
    public void ToggleTreeExpanded()
    {
        SetTreeExpanded(IsAnyCollapsed);
    }

    /// <summary>
    /// Gets whether any node of the tree is collapsed. The tree notices nodes the user expands or collapses with the next readings.
    /// </summary>
    public bool IsAnyCollapsed
    {
        get { return _isAnyCollapsed; }
        private set { SetProperty(ref _isAnyCollapsed, value); }
    }

    /// <summary>
    /// Gets or sets the function that creates the anonymized hardware report, or null if monitoring is not running.
    /// </summary>
    public Func<Task<string>> ReportProvider { get; set; }

    /// <summary>
    /// Gets whether a node can be renamed.
    /// </summary>
    /// <param name="node">The node to check.</param>
    /// <returns>True for sensors and hardware, except the duty cycle shown below a fan, whose row keeps that name.</returns>
    public static bool CanRename(SensorTreeNodeViewModel node)
    {
        return node?.Kind is SensorTreeNodeKind.Sensor or SensorTreeNodeKind.Hardware &&
               !(node.Identifier.Contains("/control/", StringComparison.Ordinal) && node.Name == LanguageResources.FanDutyCycle);
    }

    /// <summary>
    /// Renames a sensor or hardware.
    /// </summary>
    /// <param name="node">The node to rename.</param>
    /// <param name="name">The new name, or empty to restore the default name.</param>
    public void Rename(SensorTreeNodeViewModel node, string name)
    {
        if (CanRename(node))
        {
            RenameRequested?.Invoke(GetSourceIdentifier(node), name ?? string.Empty);
        }
    }

    /// <summary>
    /// Corrects the reading of a sensor.
    /// </summary>
    /// <param name="node">The sensor.</param>
    /// <param name="values">The values of its parameters.</param>
    public void Correct(SensorTreeNodeViewModel node, IReadOnlyList<float> values)
    {
        CorrectionRequested?.Invoke(node.Identifier, values);
    }

    /// <summary>
    /// Gets the row with the control of a fan or pump: the duty cycle itself, or the one shown below a fan.
    /// </summary>
    /// <param name="node">The row of the duty cycle or fan.</param>
    /// <returns>The sensor with the control, or null if there is none.</returns>
    public static SensorTreeNodeSnapshot GetControl(SensorTreeNodeViewModel node)
    {
        SensorTreeNodeSnapshot snapshot = node?.Snapshot;
        if (snapshot?.Kind != SensorTreeNodeKind.Sensor)
            return null;

        return snapshot.Control != null ? snapshot : snapshot.Children.FirstOrDefault(child => child.Control != null);
    }

    /// <summary>
    /// Fixes a duty cycle, or hands it back to the hardware.
    /// </summary>
    /// <param name="sensor">The sensor with the control.</param>
    /// <param name="value">The duty cycle in percent, or null for the control by the hardware.</param>
    public void SetDutyCycle(SensorTreeNodeSnapshot sensor, float? value)
    {
        DutyCycleRequested?.Invoke(sensor.Identifier, value);
    }

    /// <summary>
    /// Gets the identifier that the hardware library uses for a node, also when the node is a copy in another grouping.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The library identifier.</returns>
    private static string GetSourceIdentifier(SensorTreeNodeViewModel node)
    {
        // Hardware grouped by sensor type is copied as "type/<hardware>/<sensor type>".
        if (node.Kind == SensorTreeNodeKind.Hardware && node.Identifier.StartsWith("type/", StringComparison.Ordinal))
        {
            string identifier = node.Identifier.Substring("type/".Length);
            return identifier.Substring(0, identifier.LastIndexOf('/'));
        }

        return node.Identifier;
    }

    /// <summary>
    /// Gets the sensor mapping assistant.
    /// </summary>
    public SensorMappingViewModel Mapping { get; } = new();

    /// <summary>
    /// Gets whether the board has temperature sensors without a name, the only ones the sensor mapping assistant judges.
    /// </summary>
    public bool HasUnnamedBoardSensors => SensorMappingAnalyzer.HasUnnamedSensors(_snapshot);

    /// <summary>
    /// Occurs when a view choice that is kept between sessions changes.
    /// </summary>
    public event Action SettingsChanged;

    /// <summary>
    /// Restores view choices from a previous session.
    /// </summary>
    /// <param name="settings">The stored view choices.</param>
    public void ApplySettings(ViewSettings settings)
    {
        _hiddenSensors.Clear();
        _hiddenSensors.UnionWith(settings.HiddenSensors ?? []);

        // The former grouping by sensor type A to Z became the grouping by sensor type ordered by name. Stored orders
        // by value, minimum, maximum or average moved to the column captions, so they load as the default order.
        SensorGrouping grouping = settings.Grouping == SensorGrouping.SensorTypeAlphabetical ? SensorGrouping.SensorType : settings.Grouping;
        SelectedGrouping = Groupings.FirstOrDefault(option => option.Grouping == grouping) ?? Groupings[0];
        IsSortedByName = settings.SortOrder == SensorSortOrder.Name || settings.Grouping == SensorGrouping.SensorTypeAlphabetical;
        // Show hidden took over the former switch Advanced values, so a stored Advanced values turns it on once.
        ShowHidden = settings.ShowHidden || settings.ShowAdvanced;
        IsDetailsVisible = settings.IsDetailsVisible;
        DetailsWidth = settings.DetailsWidth is > 0 and < 10000 ? settings.DetailsWidth : MainWindowDefaults.DetailsWidth;
        WebServerPort = settings.WebServerPort is > 0 and < 65536 ? settings.WebServerPort : 8085;
        IsWebServerLocalOnly = settings.IsWebServerLocalOnly;
        WebServerUserName = settings.WebServerUserName ?? string.Empty;
        _webServerPasswordHash = settings.WebServerPasswordHash;
        IsWebServerSignInEnabled = settings.IsWebServerSignInEnabled;
        IsWebServerEnabled = settings.IsWebServerEnabled;
        SelectedLogInterval = LogIntervals.FirstOrDefault(choice => choice.Value == settings.LogInterval) ?? LogIntervals[0];
        SelectedLogFile = LogFiles.First(choice => choice.Value == settings.LogFilePerDay);
        IsLoggingEnabled = settings.IsLoggingEnabled;
        LogDirectory = settings.LogDirectory;
        GadgetPosition = settings.GadgetPosition is [int x, int y] ? (x, y) : null;
        WindowPosition = settings.WindowPosition is [int left, int top] ? (left, top) : null;
        WindowSize = settings.WindowSize is [> 0 and < 100000 and var width, > 0 and < 100000 and var height] ? (width, height) : null;
        IsWindowMaximized = settings.IsWindowMaximized;
        IsGadgetVisible = settings.IsGadgetVisible;
        UseFahrenheit = settings.UseFahrenheit;
        IsTrayIconEnabled = settings.IsTrayIconEnabled;
        _trayTooltipSensors.Clear();
        _trayTooltipSensors.AddRange((settings.TrayTooltipSensors ?? []).Distinct());
        IsMinimizeToTray = settings.IsMinimizeToTray;
        IsMinimizeOnClose = settings.IsMinimizeOnClose;
        SelectedStartView = StartViews.FirstOrDefault(option => option.View == settings.StartView) ?? StartViews[0];
        SelectedTheme = Themes.FirstOrDefault(option => option.Theme == settings.Theme) ?? Themes[0];
        SelectedThemeMode = ThemeModes.FirstOrDefault(choice => choice.Value == settings.ThemeMode) ?? ThemeModes[0];
        SelectedLanguage = Languages.FirstOrDefault(choice => choice.Value == settings.Language) ?? Languages[0];
        _startLanguage = SelectedLanguage.Value;
        OnPropertyChanged(nameof(IsLanguageChanged));
        // A font that is no longer installed falls back to the default, as the font choice shows it.
        FontFamily = FontFamilies.Any(choice => choice.Value == settings.FontFamily) ? settings.FontFamily : null;
        SelectedFontSize = FontSizes.FirstOrDefault(choice => choice.Value == settings.FontSize) ?? FontSizes[0];
        SelectedPollInterval = PollIntervals.FirstOrDefault(choice => choice.Value == settings.PollInterval) ?? PollIntervals[1];
        SelectedHistoryWindow = HistoryWindows.FirstOrDefault(choice => choice.Value == settings.HistoryWindow) ?? HistoryWindows[1];
        SelectedSmartInterval = SmartIntervals.FirstOrDefault(choice => choice.Value == settings.SmartInterval) ?? SmartIntervals[0];
        StartMinimized = settings.StartMinimized;
        IsAutoUpdateEnabled = settings.IsAutoUpdateEnabled;
        IncludePreReleases = settings.IncludePreReleases;
        // An interval that is none of the choices is a custom one.
        int hours = Math.Clamp(settings.UpdateIntervalHours, 1, 8760);
        CustomUpdateInterval = hours;
        SelectedUpdateInterval = UpdateIntervals.FirstOrDefault(choice => choice.Value == hours) ?? UpdateIntervals[^1];
        LastUpdateCheck = settings.LastUpdateCheck;
        IsDashboardVisible = settings.StartView switch
        {
            StartView.Sensors => false,
            StartView.Dashboard => true,
            _ => settings.IsDashboardVisible
        };
        Tiles.Clear();

        _categories.Clear();
        _categories.AddRange((settings.DashboardCategories ?? []).Select(name => name?.Trim()).Where(name => !string.IsNullOrEmpty(name)).Distinct());

        foreach (string identifier in (settings.PinnedSensors ?? []).Distinct())
        {
            string category = settings.TileCategories?.GetValueOrDefault(identifier);
            Tiles.Add(new DashboardTileViewModel(identifier) { Category = _categories.Contains(category) ? category : string.Empty });
        }

        UpdateSections();

        _expandedNodes.Clear();
        foreach (KeyValuePair<string, bool> node in settings.ExpandedNodes ?? [])
            _expandedNodes[node.Key] = node.Value;

        _hiddenColumns.Clear();
        _hiddenColumns.UnionWith((settings.HiddenColumns ?? []).Where(column => column is "Value" or "Min" or "Max" or "Average"));
        OnPropertyChanged(nameof(ShowValueColumn));
        OnPropertyChanged(nameof(ShowMinColumn));
        OnPropertyChanged(nameof(ShowMaxColumn));
        OnPropertyChanged(nameof(ShowAverageColumn));

        ColumnWidths.Clear();
        foreach (KeyValuePair<string, string> column in settings.ColumnWidths ?? [])
        {
            if (column.Value != null)
                ColumnWidths[column.Key] = column.Value;
        }

        _limits.Clear();
        foreach (KeyValuePair<string, float> limit in settings.SensorLimits ?? [])
            _limits[limit.Key] = limit.Value;

        _lowLimits.Clear();
        foreach (KeyValuePair<string, float> limit in settings.SensorLowLimits ?? [])
            _lowLimits[limit.Key] = limit.Value;

        _automaticLimitsOff.Clear();
        _automaticLimitsOff.UnionWith(settings.AutomaticLimitsOff ?? []);
        IsAutomaticLimitEnabled = settings.IsAutomaticLimitEnabled;

        foreach (HardwareGroupOption option in HardwareGroups)
            option.IsEnabled = !(settings.DisabledHardware ?? []).Contains(option.Group.ToString());
        ExcludeUsbDrives = settings.ExcludeUsbDrives;

        _warnedDrives.Clear();
        foreach (KeyValuePair<string, string> drive in settings.WarnedDrives ?? [])
            _warnedDrives[drive.Key] = drive.Value;

        OnPropertyChanged(nameof(HasTiles));
        UpdateTree();
    }

    /// <summary>
    /// Gets the view choices to keep for the next session.
    /// </summary>
    /// <returns>The current view choices.</returns>
    public ViewSettings GetSettings()
    {
        return new ViewSettings
        {
            Grouping = SelectedGrouping.Grouping,
            SortOrder = IsSortedByName ? SensorSortOrder.Name : SensorSortOrder.Default,
            ShowHidden = ShowHidden,
            IsDetailsVisible = IsDetailsVisible,
            DetailsWidth = DetailsWidth,
            IsWebServerEnabled = IsWebServerEnabled,
            IsLoggingEnabled = IsLoggingEnabled,
            LogInterval = SelectedLogInterval.Value,
            LogFilePerDay = SelectedLogFile.Value,
            LogDirectory = LogDirectory,
            IsGadgetVisible = IsGadgetVisible,
            GadgetPosition = GadgetPosition is { } position ? [position.X, position.Y] : null,
            WindowPosition = WindowPosition is { } windowPosition ? [windowPosition.X, windowPosition.Y] : null,
            WindowSize = WindowSize is { } windowSize ? [windowSize.Width, windowSize.Height] : null,
            IsWindowMaximized = IsWindowMaximized,
            HiddenColumns = _hiddenColumns.Order(StringComparer.Ordinal).ToList(),
            ColumnWidths = new Dictionary<string, string>(ColumnWidths),
            UseFahrenheit = UseFahrenheit,
            IsTrayIconEnabled = IsTrayIconEnabled,
            TrayTooltipSensors = new List<string>(_trayTooltipSensors),
            IsMinimizeToTray = IsMinimizeToTray,
            IsMinimizeOnClose = IsMinimizeOnClose,
            IsWebServerLocalOnly = IsWebServerLocalOnly,
            WebServerPort = WebServerPort,
            IsWebServerSignInEnabled = IsWebServerSignInEnabled,
            WebServerUserName = WebServerUserName,
            WebServerPasswordHash = _webServerPasswordHash,
            IsDashboardVisible = IsDashboardVisible,
            StartView = SelectedStartView.View,
            Theme = SelectedTheme.Theme,
            ThemeMode = SelectedThemeMode.Value,
            Language = SelectedLanguage.Value,
            FontFamily = FontFamily,
            FontSize = SelectedFontSize.Value,
            PollInterval = SelectedPollInterval.Value,
            HistoryWindow = SelectedHistoryWindow.Value,
            SmartInterval = SelectedSmartInterval.Value,
            StartMinimized = StartMinimized,
            IsAutoUpdateEnabled = IsAutoUpdateEnabled,
            UpdateIntervalHours = UpdateIntervalHours,
            IncludePreReleases = IncludePreReleases,
            LastUpdateCheck = LastUpdateCheck,
            PinnedSensors = Tiles.Select(tile => tile.Identifier).ToList(),
            DashboardCategories = _categories.ToList(),
            TileCategories = Tiles.Where(tile => tile.Category.Length > 0).ToDictionary(tile => tile.Identifier, tile => tile.Category),
            HiddenSensors = _hiddenSensors.Order(StringComparer.Ordinal).ToList(),
            SensorLimits = new Dictionary<string, float>(_limits),
            SensorLowLimits = new Dictionary<string, float>(_lowLimits),
            IsAutomaticLimitEnabled = IsAutomaticLimitEnabled,
            AutomaticLimitsOff = _automaticLimitsOff.Order(StringComparer.Ordinal).ToList(),
            DisabledHardware = DisabledHardware.Select(group => group.ToString()).ToList(),
            ExcludeUsbDrives = ExcludeUsbDrives,
            WarnedDrives = new Dictionary<string, string>(_warnedDrives),
            ExpandedNodes = new Dictionary<string, bool>(_expandedNodes)
        };
    }

    /// <summary>
    /// Gets the available arrangements of the sensor tree.
    /// </summary>
    public IReadOnlyList<SensorGroupingOption> Groupings { get; } =
    [
        new(SensorGrouping.Hardware, LanguageResources.GroupingHardware),
        new(SensorGrouping.SensorType, LanguageResources.GroupingSensorType)
    ];

    /// <summary>
    /// Gets or sets the current arrangement of the sensor tree.
    /// </summary>
    public SensorGroupingOption SelectedGrouping
    {
        get { return _selectedGrouping; }
        set
        {
            if (value != null && SetProperty(ref _selectedGrouping, value))
            {
                SelectedNode = null;
                UpdateTree();
                OnPropertyChanged(nameof(Hardware));
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Changes the order of the sensors below one row: descending, ascending, then back to the general order.
    /// </summary>
    /// <param name="node">The row.</param>
    /// <param name="column">The column: "Value", "Min", "Max" or "Average".</param>
    public void ToggleGroupSort(SensorTreeNodeViewModel node, string column)
    {
        if (node?.HasCaptions != true || !Enum.TryParse(column + "Descending", out SensorSortOrder descending))
        {
            return;
        }

        SensorSortOrder ascending = descending + 1;

        if (!_groupSortOrders.TryGetValue(node.Identifier, out SensorSortOrder current) || (current != descending && current != ascending))
        {
            _groupSortOrders[node.Identifier] = descending;
        }
        else if (current == descending)
        {
            _groupSortOrders[node.Identifier] = ascending;
        }
        else
        {
            _groupSortOrders.Remove(node.Identifier);
        }

        UpdateTree();
    }

    /// <summary>
    /// Shows the column captions in the rows that list sensors, with an arrow at the column a row is sorted by.
    /// </summary>
    /// <param name="nodes">The nodes to update.</param>
    private void SetCaptions(IEnumerable<SensorTreeNodeViewModel> nodes)
    {
        foreach (SensorTreeNodeViewModel node in nodes)
        {
            if (node.HasCaptions)
            {
                _groupSortOrders.TryGetValue(node.Identifier, out SensorSortOrder order);
                node.SetCaptions(Caption(LanguageResources.ColumnValue, order, SensorSortOrder.ValueDescending),
                                 Caption(LanguageResources.ColumnMinimum, order, SensorSortOrder.MinDescending),
                                 Caption(LanguageResources.ColumnMaximum, order, SensorSortOrder.MaxDescending),
                                 Caption(LanguageResources.ColumnAverage, order, SensorSortOrder.AverageDescending));
            }

            SetCaptions(node.Children);
        }

        static string Caption(string caption, SensorSortOrder order, SensorSortOrder descending)
        {
            return order == descending ? caption + " \u25BC" : order == descending + 1 ? caption + " \u25B2" : caption;
        }
    }

    /// <summary>
    /// Gets or sets whether the main categories of the tree, devices or sensor types, are ordered by name instead of
    /// the default order. The sensors below them keep their order.
    /// </summary>
    public bool IsSortedByName
    {
        get { return _isSortedByName; }
        set
        {
            if (SetProperty(ref _isSortedByName, value))
            {
                OnPropertyChanged(nameof(SortOrderName));
                UpdateTree();
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets the localized name of the current order of the main categories.
    /// </summary>
    public string SortOrderName => IsSortedByName ? LanguageResources.SortName : LanguageResources.SortDefault;

    /// <summary>
    /// Gets or sets the text that hardware or sensor names must contain.
    /// </summary>
    public string FilterText
    {
        get { return _filterText; }
        set
        {
            if (SetProperty(ref _filterText, value ?? string.Empty))
            {
                UpdateTree();
            }
        }
    }

    /// <summary>
    /// Property name prefixes of the details that are listed last, under their own heading.
    /// </summary>
    private static readonly string[] AdvancedPropertyPrefixes = ["PCIe ", "Throttle ", "Advanced "];

    /// <summary>
    /// Gets or sets whether hidden sensors are shown: those the user hid and those that are hidden by default.
    /// </summary>
    public bool ShowHidden
    {
        get { return _showHidden; }
        set
        {
            if (SetProperty(ref _showHidden, value))
            {
                UpdateTree();
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Renames a sensor by its library identifier, for example from the sensor mapping.
    /// </summary>
    /// <param name="identifier">The sensor identifier.</param>
    /// <param name="name">The new name, or empty to restore the default name.</param>
    public void RenameSensor(string identifier, string name)
    {
        RenameRequested?.Invoke(identifier, name ?? string.Empty);
    }

    /// <summary>
    /// Hides a sensor by its identifier, for example an unconnected input found by the sensor mapping.
    /// </summary>
    /// <param name="identifier">The sensor identifier.</param>
    public void HideSensor(string identifier)
    {
        if (_hiddenSensors.Add(identifier))
        {
            UpdateTree();
            SettingsChanged?.Invoke();
        }
    }

    /// <summary>
    /// Hides or shows the given sensors, including all sensors below the given hardware and categories.
    /// </summary>
    /// <param name="nodes">The selected nodes.</param>
    /// <param name="isHidden">True to hide the sensors, false to show them again.</param>
    public void SetHidden(IEnumerable<SensorTreeNodeViewModel> nodes, bool isHidden)
    {
        foreach (string identifier in nodes.SelectMany(GetSensorIdentifiers).ToList())
        {
            if (isHidden)
            {
                _hiddenSensors.Add(identifier);
            }
            else
            {
                _hiddenSensors.Remove(identifier);
            }
        }

        UpdateTree();
        SettingsChanged?.Invoke();
    }

    /// <summary>
    /// Gets whether the user hid one of the given sensors or a sensor below the given nodes, so that Show brings one back.
    /// Sensors that are hidden by default stay hidden.
    /// </summary>
    /// <param name="nodes">The selected nodes.</param>
    /// <returns>True if a sensor among them is hidden by the user.</returns>
    public bool IsAnyHidden(IEnumerable<SensorTreeNodeViewModel> nodes)
    {
        return nodes.SelectMany(GetSensorIdentifiers).Any(_hiddenSensors.Contains);
    }

    /// <summary>
    /// Gets the identifiers of a sensor or of all sensors below a node.
    /// </summary>
    /// <param name="node">The node to search.</param>
    /// <returns>The sensor identifiers.</returns>
    private static IEnumerable<string> GetSensorIdentifiers(SensorTreeNodeViewModel node)
    {
        return node.Kind == SensorTreeNodeKind.Sensor
            ? [node.Identifier]
            : node.Children.SelectMany(GetSensorIdentifiers);
    }

    /// <summary>
    /// Marks the hidden sensors that are shown.
    /// </summary>
    /// <param name="nodes">The nodes to mark.</param>
    private void MarkHidden(IEnumerable<SensorTreeNodeViewModel> nodes)
    {
        foreach (SensorTreeNodeViewModel node in nodes)
        {
            node.IsHidden = node.Kind == SensorTreeNodeKind.Sensor && (_hiddenSensors.Contains(node.Identifier) || node.Snapshot is { IsAdvanced: true });
            MarkHidden(node.Children);
        }
    }

    /// <summary>
    /// Gets the root nodes of the sensor tree.
    /// </summary>
    public ObservableCollection<SensorTreeNodeViewModel> Hardware
    {
        get { return _trees[SelectedGrouping.Grouping]; }
    }

    /// <summary>
    /// Gets or sets the selected tree node.
    /// </summary>
    public SensorTreeNodeViewModel SelectedNode
    {
        get { return _selectedNode; }
        set
        {
            if (SetProperty(ref _selectedNode, value))
            {
                UpdateDetails();
                UpdateSelectedHistory();
            }
        }
    }

    /// <summary>
    /// The number of readings kept per sensor for the history in the details pane, one per poll, so that it covers the
    /// chosen time window.
    /// </summary>
    private int SensorHistoryLength => SelectedHistoryWindow.Value * 60_000 / SelectedPollInterval.Value;

    /// <summary>
    /// Gets the caption of the history in the details pane with its time window.
    /// </summary>
    public string HistoryTitle => string.Format(CultureInfo.CurrentCulture, LanguageResources.HistoryLabelFormat, SelectedHistoryWindow.Name);

    /// <summary>
    /// Gets the recent readings of the selected sensor, oldest first, or an empty list if no sensor is selected.
    /// </summary>
    public IReadOnlyList<float> SelectedHistory
    {
        get { return _selectedHistory; }
        private set { SetProperty(ref _selectedHistory, value); }
    }

    /// <summary>
    /// Gets the lowest and highest reading of the selected history as text.
    /// </summary>
    public string SelectedHistoryRange
    {
        get { return _selectedHistoryRange; }
        private set { SetProperty(ref _selectedHistoryRange, value); }
    }

    /// <summary>
    /// Adds the readings of a snapshot to the history of each sensor.
    /// </summary>
    private void RecordHistories(SensorTreeSnapshot snapshot)
    {
        HashSet<string> present = [];

        void Record(SensorTreeNodeSnapshot node)
        {
            if (node.Kind == SensorTreeNodeKind.Sensor)
                present.Add(node.Identifier);

            if (node.Kind == SensorTreeNodeKind.Sensor && node.Value is { } value && !float.IsNaN(value))
            {
                if (!_histories.TryGetValue(node.Identifier, out Queue<float> history))
                {
                    history = new Queue<float>();
                    _histories.Add(node.Identifier, history);
                }

                history.Enqueue(value);

                while (history.Count > SensorHistoryLength)
                    history.Dequeue();
            }

            foreach (SensorTreeNodeSnapshot child in node.Children)
                Record(child);
        }

        foreach (SensorTreeNodeSnapshot root in snapshot.Roots)
            Record(root);

        // Hardware that was removed or switched off keeps no history.
        foreach (string identifier in _histories.Keys.Where(identifier => !present.Contains(identifier)).ToList())
            _histories.Remove(identifier);
    }

    /// <summary>
    /// Shows the history of the selected sensor.
    /// </summary>
    private void UpdateSelectedHistory()
    {
        if (SelectedNode is { Kind: SensorTreeNodeKind.Sensor } node && _histories.TryGetValue(node.Identifier, out Queue<float> history) && history.Count > 1)
        {
            float[] values = history.ToArray();
            SelectedHistory = values;
            SelectedHistoryRange = string.Format(CultureInfo.CurrentCulture,
                LanguageResources.HistoryRangeFormat,
                Formatting.SensorValueFormatter.Format(node.Snapshot.SensorType, values.Min(), node.Snapshot.IsTemperatureDifference),
                Formatting.SensorValueFormatter.Format(node.Snapshot.SensorType, values.Max(), node.Snapshot.IsTemperatureDifference));
        }
        else
        {
            SelectedHistory = [];
            SelectedHistoryRange = string.Empty;
        }
    }

    /// <summary>
    /// Gets the details of the selected tree node and the hardware that provides it.
    /// </summary>
    public IReadOnlyList<DetailViewModel> Details
    {
        get { return _details; }
        private set
        {
            if (SetProperty(ref _details, value))
                OnPropertyChanged(nameof(IsDetailsEmpty));
        }
    }

    /// <summary>
    /// Gets the summaries of the selected hardware: one for a device, one for each device of a group or of the
    /// computer, and those of the whole computer while nothing is selected.
    /// </summary>
    public IReadOnlyList<SummaryCardViewModel> Summaries
    {
        get { return _summaries; }
        private set
        {
            if (SetProperty(ref _summaries, value))
                OnPropertyChanged(nameof(IsDetailsEmpty));
        }
    }

    /// <summary>
    /// Gets whether the details have nothing to show.
    /// </summary>
    public bool IsDetailsEmpty => Details.Count == 0 && Summaries.Count == 0;

    /// <summary>
    /// Gets the identifier of the drive whose SMART values belong to the selected node, or null when there are none.
    /// </summary>
    public string SmartIdentifier
    {
        get { return _smartIdentifier; }
        private set { SetProperty(ref _smartIdentifier, value); }
    }

    /// <summary>
    /// Gets the health verdict of the drive that belongs to the selected node, or null when it has no SMART values.
    /// </summary>
    public SmartVerdictViewModel SmartVerdict
    {
        get { return _smartVerdict; }
        private set { SetProperty(ref _smartVerdict, value); }
    }

    /// <summary>
    /// Gets whether the selected node belongs to hardware with memory details: the timings in use or a memory module.
    /// </summary>
    public bool HasMemoryDetails
    {
        get { return _hasMemoryDetails; }
        private set { SetProperty(ref _hasMemoryDetails, value); }
    }

    /// <summary>
    /// Gets the memory timings in use and the memory modules from the latest snapshot.
    /// </summary>
    /// <returns>The timings and the modules; both empty before the first snapshot.</returns>
    public (IReadOnlyList<MemoryTimingViewModel> Timings, IReadOnlyList<MemoryModuleViewModel> Modules) GetMemoryTable()
    {
        return _snapshot == null ? ([], []) : (MemoryTable.GetTimings(_snapshot.Roots), MemoryTable.GetModules(_snapshot.Roots));
    }

    /// <summary>
    /// Gets or sets where the SMART values of each day are kept, or null to keep none.
    /// </summary>
    public SmartHistory SmartHistory { get; set; }

    /// <summary>
    /// Gets the drives that are not rated good as one line of text, or null if all are.
    /// </summary>
    public string DriveWarning
    {
        get { return _driveWarning; }
        private set { SetProperty(ref _driveWarning, value); }
    }

    /// <summary>
    /// Rates every drive of the latest snapshot and adds its SMART values to its history. A drive that is not rated
    /// good raises a warning once, and again only when the reasons change, so a known state does not warn with every
    /// start of the app.
    /// </summary>
    private void UpdateDrives()
    {
        List<string> warnings = [];
        bool changed = false;

        void Visit(SensorTreeNodeSnapshot node)
        {
            if (node.Kind == SensorTreeNodeKind.Sensor)
                return;

            foreach (SensorTreeNodeSnapshot child in node.Children)
                Visit(child);

            if (node.Kind != SensorTreeNodeKind.Hardware || node.Properties == null)
                return;

            // The properties are read again only now and then; between that the same ones come back.
            if (!_drives.TryGetValue(node.Identifier, out var drive) || !ReferenceEquals(drive.Properties, node.Properties))
            {
                IReadOnlyList<SmartHistoryEntry> history = SmartHistory?.Record(node.Identifier, node.Properties);
                drive = (node.Properties, history, SmartTable.Assess(node.Properties, history));
                _drives[node.Identifier] = drive;
            }

            if (drive.Verdict == null)
                return;

            if (drive.Verdict.Level == 0)
            {
                changed |= _warnedDrives.Remove(node.Identifier);
                return;
            }

            warnings.Add(string.Format(CultureInfo.CurrentCulture, LanguageResources.SmartDriveItemFormat, node.Name, drive.Verdict.Title));

            if (!_warnedDrives.TryGetValue(node.Identifier, out string warned) || warned != drive.Verdict.Warned)
            {
                _warnedDrives[node.Identifier] = drive.Verdict.Warned;
                changed = true;
                LimitExceeded?.Invoke(string.Format(CultureInfo.CurrentCulture, LanguageResources.SmartDriveWarningFormat, node.Name, drive.Verdict.Title, string.Join(" ", drive.Verdict.Reasons)));
            }
        }

        foreach (SensorTreeNodeSnapshot root in _snapshot.Roots)
            Visit(root);

        DriveWarning = warnings.Count == 0 ? null : string.Format(CultureInfo.CurrentCulture, LanguageResources.SmartDrivesFormat, string.Join(", ", warnings));

        if (changed)
            SettingsChanged?.Invoke();
    }

    /// <summary>
    /// Raised after each update of the tree, for windows that show more about one device.
    /// </summary>
    public event Action Updated;

    /// <summary>
    /// Gets the SMART table of a drive from the latest snapshot.
    /// </summary>
    /// <param name="identifier">The hardware identifier of the drive.</param>
    /// <returns>The drive name, its health verdict and its SMART lines; nothing when the drive is gone.</returns>
    public (string Name, SmartVerdictViewModel Verdict, IReadOnlyList<SmartRowViewModel> Rows, DateOnly? Since) GetSmartTable(string identifier)
    {
        SensorTreeNodeSnapshot Find(IEnumerable<SensorTreeNodeSnapshot> nodes)
        {
            foreach (SensorTreeNodeSnapshot node in nodes)
            {
                if (node.Kind != SensorTreeNodeKind.Sensor && (node.Identifier == identifier ? node : Find(node.Children)) is { } found)
                    return found;
            }

            return null;
        }

        SensorTreeNodeSnapshot drive = _snapshot == null ? null : Find(_snapshot.Roots);
        _drives.TryGetValue(identifier, out var known);
        return (drive?.Name, known.Verdict, SmartTable.Build(drive?.Properties, known.History), SmartTable.GetReference(known.History)?.Date);
    }

    /// <summary>
    /// Gets or sets whether the details pane is visible.
    /// </summary>
    public bool IsDetailsVisible
    {
        get { return _isDetailsVisible; }
        set
        {
            if (SetProperty(ref _isDetailsVisible, value))
            {
                OnPropertyChanged(nameof(IsDetailsPaneVisible));
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets or sets whether the dashboard is shown instead of the sensor tree.
    /// </summary>
    public bool IsDashboardVisible
    {
        get { return _isDashboardVisible; }
        set
        {
            if (SetProperty(ref _isDashboardVisible, value))
            {
                OnPropertyChanged(nameof(IsSensorViewVisible));
                OnPropertyChanged(nameof(IsDetailsPaneVisible));
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets whether the details pane is shown, which belongs to the sensor tree and not to the dashboard.
    /// </summary>
    public bool IsDetailsPaneVisible => IsDetailsVisible && !IsDashboardVisible;

    /// <summary>
    /// Gets the choices for the view shown after the start.
    /// </summary>
    public IReadOnlyList<StartViewOption> StartViews { get; } =
    [
        new(StartView.Last, LanguageResources.StartViewLast),
        new(StartView.Sensors, LanguageResources.SensorsLabel),
        new(StartView.Dashboard, LanguageResources.DashboardLabel)
    ];

    /// <summary>
    /// Gets or sets the view shown after the start.
    /// </summary>
    public StartViewOption SelectedStartView
    {
        get { return _selectedStartView; }
        set
        {
            if (value != null && SetProperty(ref _selectedStartView, value))
            {
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets the choices for the design of the program.
    /// </summary>
    public IReadOnlyList<ThemeOption> Themes { get; } =
    [
        new(AppTheme.GoldenTimes, LanguageResources.ThemeGoldenTimes),
        new(AppTheme.Classic, LanguageResources.ThemeClassic)
    ];

    /// <summary>
    /// Gets or sets the design of the program.
    /// </summary>
    public ThemeOption SelectedTheme
    {
        get { return _selectedTheme; }
        set
        {
            if (value != null && SetProperty(ref _selectedTheme, value))
            {
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets the kinds of hardware that the options switch on or off.
    /// </summary>
    public IReadOnlyList<HardwareGroupOption> HardwareGroups { get; }

    /// <summary>
    /// Gets the choice for the drives, on which leaving out USB drives depends.
    /// </summary>
    public HardwareGroupOption StorageGroup => HardwareGroups.First(option => option.Group == HardwareGroup.Storage);

    /// <summary>
    /// Gets the kinds of hardware the app leaves alone.
    /// </summary>
    public IEnumerable<HardwareGroup> DisabledHardware => HardwareGroups.Where(option => !option.IsEnabled).Select(option => option.Group);

    /// <summary>
    /// Gets or sets whether the app leaves out drives connected through USB.
    /// </summary>
    public bool ExcludeUsbDrives
    {
        get { return _excludeUsbDrives; }
        set
        {
            if (SetProperty(ref _excludeUsbDrives, value))
                OnHardwareChanged();
        }
    }

    private void OnHardwareChanged()
    {
        SettingsChanged?.Invoke();
    }

    /// <summary>
    /// Gets the choices for showing the design light or dark.
    /// </summary>
    public IReadOnlyList<Choice<AppThemeMode>> ThemeModes { get; } =
    [
        new(AppThemeMode.System, LanguageResources.ThemeModeSystem),
        new(AppThemeMode.Light, LanguageResources.ThemeModeLight),
        new(AppThemeMode.Dark, LanguageResources.ThemeModeDark)
    ];

    /// <summary>
    /// Gets the choices for the language of the app: like Windows, or one of the languages it has texts for, each in
    /// its own language. A language with more than one variant, such as Portuguese, names the country as well.
    /// </summary>
    public IReadOnlyList<Choice<string>> Languages { get; } =
        new[] { new Choice<string>(null, LanguageResources.LanguageSystem) }
            .Concat(AppCulture.SupportedCultureNames.Select(name =>
            {
                CultureInfo culture = CultureInfo.GetCultureInfo(name);
                bool hasVariants = AppCulture.SupportedCultureNames.Count(other => CultureInfo.GetCultureInfo(other).Parent.Name == culture.Parent.Name) > 1;
                return new Choice<string>(name, culture.TextInfo.ToTitleCase(hasVariants ? culture.NativeName : culture.Parent.NativeName));
            }))
            .ToList();

    /// <summary>
    /// Gets or sets the language of the app, which applies from the next start.
    /// </summary>
    public Choice<string> SelectedLanguage
    {
        get { return _selectedLanguage; }
        set
        {
            if (value != null && SetProperty(ref _selectedLanguage, value))
            {
                OnPropertyChanged(nameof(IsLanguageChanged));
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets whether another language was chosen than the app started with, so a restart is needed to see it.
    /// </summary>
    public bool IsLanguageChanged => _selectedLanguage.Value != _startLanguage;

    /// <summary>
    /// Gets or sets whether the design is shown light, dark or like the system.
    /// </summary>
    public Choice<AppThemeMode> SelectedThemeMode
    {
        get { return _selectedThemeMode; }
        set
        {
            if (value != null && SetProperty(ref _selectedThemeMode, value))
            {
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets the choices for the font family: the default, then the installed fonts.
    /// </summary>
    public IReadOnlyList<Choice<string>> FontFamilies
    {
        get { return _fontFamilies; }
        private set
        {
            if (SetProperty(ref _fontFamilies, value))
            {
                OnPropertyChanged(nameof(SelectedFontFamily));
            }
        }
    }

    /// <summary>
    /// Offers the installed fonts for the font choice.
    /// </summary>
    /// <param name="families">The names of the installed font families.</param>
    public void SetFontFamilies(IEnumerable<string> families)
    {
        FontFamilies = [new(null, LanguageResources.FontDefault), .. families.Select(family => new Choice<string>(family, family))];
    }

    /// <summary>
    /// Gets or sets the font family of the program, or null for the default.
    /// </summary>
    public string FontFamily
    {
        get { return _fontFamily; }
        set
        {
            if (SetProperty(ref _fontFamily, value))
            {
                OnPropertyChanged(nameof(SelectedFontFamily));
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets or sets the entry of the font choice. A stored font that is no longer installed shows as the default.
    /// </summary>
    public Choice<string> SelectedFontFamily
    {
        get { return FontFamilies.FirstOrDefault(choice => choice.Value == FontFamily) ?? FontFamilies[0]; }
        set
        {
            if (value != null)
            {
                FontFamily = value.Value;
            }
        }
    }

    /// <summary>
    /// Gets the choices for the font size.
    /// </summary>
    public IReadOnlyList<Choice<double>> FontSizes { get; } =
    [
        new(0, LanguageResources.FontDefault),
        .. new double[] { 12, 13, 14, 15, 16, 18 }.Select(size => new Choice<double>(size, size.ToString(CultureInfo.CurrentCulture)))
    ];

    /// <summary>
    /// Gets or sets the font size of the program.
    /// </summary>
    public Choice<double> SelectedFontSize
    {
        get { return _selectedFontSize; }
        set
        {
            if (value != null && SetProperty(ref _selectedFontSize, value))
            {
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets the choices for the time between two readings of the sensors.
    /// </summary>
    public IReadOnlyList<Choice<int>> PollIntervals { get; } =
        new[] { 500, 1000, 2000, 3000, 5000 }.Select(interval => new Choice<int>(interval, string.Format(CultureInfo.CurrentCulture, LanguageResources.SecondsFormat, interval / 1000.0))).ToList();

    /// <summary>
    /// Gets the choices for the least time between two lines of the CSV log, in seconds; zero writes every reading.
    /// </summary>
    public IReadOnlyList<Choice<int>> LogIntervals { get; } =
        new[] { 0, 5, 10, 30, 60, 300, 600, 1800, 3600 }.Select(seconds => new Choice<int>(seconds, seconds switch
        {
            0 => LanguageResources.LogIntervalEveryReading,
            < 60 => string.Format(CultureInfo.CurrentCulture, LanguageResources.SecondsFormat, seconds),
            < 3600 => string.Format(CultureInfo.CurrentCulture, LanguageResources.MinutesFormat, seconds / 60),
            _ => string.Format(CultureInfo.CurrentCulture, LanguageResources.HoursFormat, seconds / 3600)
        })).ToList();

    /// <summary>
    /// Gets or sets the least time between two lines of the CSV log.
    /// </summary>
    public Choice<int> SelectedLogInterval
    {
        get { return _selectedLogInterval; }
        set
        {
            if (value != null && SetProperty(ref _selectedLogInterval, value))
                SettingsChanged?.Invoke();
        }
    }

    /// <summary>
    /// Gets the choices for when the CSV log starts a new file: every day or once per session.
    /// </summary>
    public IReadOnlyList<Choice<bool>> LogFiles { get; } =
        [new(true, LanguageResources.LogFilePerDay), new(false, LanguageResources.LogFilePerSession)];

    /// <summary>
    /// Gets or sets when the CSV log starts a new file.
    /// </summary>
    public Choice<bool> SelectedLogFile
    {
        get { return _selectedLogFile; }
        set
        {
            if (value != null && SetProperty(ref _selectedLogFile, value))
                SettingsChanged?.Invoke();
        }
    }

    /// <summary>
    /// Gets the choices for the time window of the history in the details pane, in minutes.
    /// </summary>
    public IReadOnlyList<Choice<int>> HistoryWindows { get; } =
        new[] { 1, 5, 10, 30, 60 }.Select(minutes => new Choice<int>(minutes, minutes < 60
                                                                               ? string.Format(CultureInfo.CurrentCulture, LanguageResources.MinutesFormat, minutes)
                                                                               : string.Format(CultureInfo.CurrentCulture, LanguageResources.HoursFormat, minutes / 60))).ToList();

    /// <summary>
    /// Gets or sets the time window of the history in the details pane. A shorter window drops the older readings with
    /// the next update; a longer one fills up from now on.
    /// </summary>
    public Choice<int> SelectedHistoryWindow
    {
        get { return _selectedHistoryWindow; }
        set
        {
            if (value != null && SetProperty(ref _selectedHistoryWindow, value))
            {
                OnPropertyChanged(nameof(HistoryTitle));
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets the choices for how often drives are asked for their SMART data, in updates: every update or every 10th,
    /// 25th, 50th or 100th.
    /// </summary>
    public IReadOnlyList<Choice<int>> SmartIntervals { get; } =
        new[] { 1, 10, 25, 50, 100 }.Select(updates => new Choice<int>(updates, updates == 1
                                                                                ? LanguageResources.SmartIntervalEveryUpdate
                                                                                : string.Format(CultureInfo.CurrentCulture, LanguageResources.SmartIntervalFormat, updates))).ToList();

    /// <summary>
    /// Gets or sets how often drives are asked for their SMART data.
    /// </summary>
    public Choice<int> SelectedSmartInterval
    {
        get { return _selectedSmartInterval; }
        set
        {
            if (value != null && SetProperty(ref _selectedSmartInterval, value))
                SettingsChanged?.Invoke();
        }
    }

    /// <summary>
    /// Gets or sets the time between two readings of the sensors.
    /// </summary>
    public Choice<int> SelectedPollInterval
    {
        get { return _selectedPollInterval; }
        set
        {
            if (value != null && SetProperty(ref _selectedPollInterval, value))
            {
                // Readings taken at another interval would stretch or squeeze the time the history covers.
                _histories.Clear();
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets or sets whether the app looks for a newer version on its own and installs it.
    /// </summary>
    public bool IsAutoUpdateEnabled
    {
        get { return _isAutoUpdateEnabled; }
        set
        {
            if (SetProperty(ref _isAutoUpdateEnabled, value))
                SettingsChanged?.Invoke();
        }
    }

    /// <summary>
    /// Gets or sets whether pre-releases count as newer versions.
    /// </summary>
    public bool IncludePreReleases
    {
        get { return _includePreReleases; }
        set
        {
            if (SetProperty(ref _includePreReleases, value))
                SettingsChanged?.Invoke();
        }
    }

    /// <summary>
    /// Gets the choices for the time between two looks for a newer version, in hours. Zero stands for a custom time.
    /// </summary>
    public IReadOnlyList<Choice<int>> UpdateIntervals { get; } =
    [
        new(6, string.Format(CultureInfo.CurrentCulture, LanguageResources.UpdateEveryHoursFormat, 6)),
        new(12, string.Format(CultureInfo.CurrentCulture, LanguageResources.UpdateEveryHoursFormat, 12)),
        new(24, LanguageResources.UpdateDaily),
        new(168, LanguageResources.UpdateWeekly),
        new(0, LanguageResources.UpdateCustom)
    ];

    /// <summary>
    /// Gets or sets the chosen time between two looks for a newer version.
    /// </summary>
    public Choice<int> SelectedUpdateInterval
    {
        get { return _selectedUpdateInterval; }
        set
        {
            if (value != null && SetProperty(ref _selectedUpdateInterval, value))
            {
                OnPropertyChanged(nameof(IsCustomUpdateInterval));
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets whether the time between two looks for a newer version is a custom one.
    /// </summary>
    public bool IsCustomUpdateInterval
    {
        get { return SelectedUpdateInterval.Value == 0; }
    }

    /// <summary>
    /// Gets or sets the custom time between two looks for a newer version, in hours.
    /// </summary>
    public int CustomUpdateInterval
    {
        get { return _customUpdateInterval; }
        set
        {
            if (value is > 0 and <= 8760 && SetProperty(ref _customUpdateInterval, value) && IsCustomUpdateInterval)
                SettingsChanged?.Invoke();
        }
    }

    /// <summary>
    /// Gets the time between two looks for a newer version, in hours.
    /// </summary>
    public int UpdateIntervalHours
    {
        get { return IsCustomUpdateInterval ? CustomUpdateInterval : SelectedUpdateInterval.Value; }
    }

    /// <summary>
    /// Gets or sets when the app last looked for a newer version, in UTC, or null if never.
    /// </summary>
    public DateTime? LastUpdateCheck { get; set; }

    /// <summary>
    /// Gets or sets the outcome of the last look for a newer version, or null before the first.
    /// </summary>
    public string UpdateStatus
    {
        get { return _updateStatus; }
        set { SetProperty(ref _updateStatus, value); }
    }

    /// <summary>
    /// Gets or sets whether the app is looking for, or downloading, a newer version.
    /// </summary>
    public bool IsUpdating
    {
        get { return _isUpdating; }
        set { SetProperty(ref _isUpdating, value); }
    }

    /// <summary>
    /// Gets or sets whether the main window starts minimized.
    /// </summary>
    public bool StartMinimized
    {
        get { return _startMinimized; }
        set
        {
            if (SetProperty(ref _startMinimized, value))
            {
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets or sets whether the sensor tree is shown, the opposite of <see cref="IsDashboardVisible"/>.
    /// </summary>
    public bool IsSensorViewVisible
    {
        get { return !IsDashboardVisible; }
        set { IsDashboardVisible = !value; }
    }

    /// <summary>
    /// Gets the sensors pinned to the dashboard.
    /// </summary>
    public ObservableCollection<DashboardTileViewModel> Tiles { get; } = new();

    /// <summary>
    /// Gets whether any sensor is pinned to the dashboard.
    /// </summary>
    public bool HasTiles => Tiles.Count > 0;

    /// <summary>
    /// Pins the given sensors to the dashboard or removes them, including all sensors below hardware and categories.
    /// </summary>
    /// <param name="nodes">The selected nodes.</param>
    /// <param name="isPinned">True to pin the sensors, false to remove them.</param>
    public void SetPinned(IEnumerable<SensorTreeNodeViewModel> nodes, bool isPinned)
    {
        SetPinned(nodes.SelectMany(GetSensorIdentifiers), isPinned);
    }

    /// <summary>
    /// Pins sensors to the dashboard or removes them by identifier.
    /// </summary>
    /// <param name="identifiers">The sensor identifiers.</param>
    /// <param name="isPinned">True to pin the sensors, false to remove them.</param>
    public void SetPinned(IEnumerable<string> identifiers, bool isPinned)
    {
        foreach (string identifier in identifiers.ToList())
        {
            DashboardTileViewModel tile = Tiles.FirstOrDefault(item => item.Identifier == identifier);

            if (isPinned && tile == null)
            {
                Tiles.Add(new DashboardTileViewModel(identifier));
            }
            else if (!isPinned && tile != null)
            {
                Tiles.Remove(tile);
            }
        }

        OnPropertyChanged(nameof(HasTiles));
        UpdateSections();
        UpdateDashboard();
        SettingsChanged?.Invoke();
    }

    /// <summary>
    /// Gets the dashboard categories with their tiles, starting with the tiles without category.
    /// </summary>
    public ObservableCollection<DashboardSectionViewModel> Sections { get; } = new();

    /// <summary>
    /// Adds a dashboard category at the end, unless the name is empty or already taken.
    /// </summary>
    /// <param name="name">The name of the new category.</param>
    public void AddCategory(string name)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name) || _categories.Contains(name))
            return;

        _categories.Add(name);
        OnCategoriesChanged();
    }

    /// <summary>
    /// Renames a dashboard category, unless the new name is empty or already taken.
    /// </summary>
    /// <param name="name">The current name.</param>
    /// <param name="newName">The new name.</param>
    public void RenameCategory(string name, string newName)
    {
        newName = newName?.Trim();
        int index = _categories.IndexOf(name);
        if (index < 0 || string.IsNullOrEmpty(newName) || _categories.Contains(newName))
            return;

        _categories[index] = newName;
        foreach (DashboardTileViewModel tile in Tiles.Where(tile => tile.Category == name))
            tile.Category = newName;

        OnCategoriesChanged();
    }

    /// <summary>
    /// Removes a dashboard category. Its tiles stay on the dashboard without category.
    /// </summary>
    /// <param name="name">The name of the category.</param>
    public void RemoveCategory(string name)
    {
        if (!_categories.Remove(name))
            return;

        foreach (DashboardTileViewModel tile in Tiles.Where(tile => tile.Category == name))
            tile.Category = string.Empty;

        OnCategoriesChanged();
    }

    /// <summary>
    /// Moves a dashboard category up or down in the order.
    /// </summary>
    /// <param name="name">The name of the category.</param>
    /// <param name="offset">-1 to move it up, 1 to move it down.</param>
    public void MoveCategory(string name, int offset)
    {
        int index = _categories.IndexOf(name);
        int target = index + offset;
        if (index < 0 || target < 0 || target >= _categories.Count)
            return;

        _categories.RemoveAt(index);
        _categories.Insert(target, name);
        OnCategoriesChanged();
    }

    /// <summary>
    /// Moves a tile into a category, next to another tile or at the end of the category.
    /// </summary>
    /// <param name="tile">The tile to move.</param>
    /// <param name="category">The target category, or an empty string for none.</param>
    /// <param name="target">The tile to place it next to, or null to place it at the end of the category.</param>
    /// <param name="after">True to place it after the target tile instead of before it.</param>
    public void MoveTile(DashboardTileViewModel tile, string category, DashboardTileViewModel target = null, bool after = false)
    {
        if (tile == target || !Tiles.Contains(tile) || category.Length > 0 && !_categories.Contains(category))
            return;

        Tiles.Remove(tile);
        tile.Category = category;

        int index = target != null && Tiles.IndexOf(target) is >= 0 and int position
            ? position + (after ? 1 : 0)
            : Tiles.Count;
        Tiles.Insert(index, tile);

        OnCategoriesChanged();
    }

    /// <summary>
    /// Shows and stores a change of the categories or of the place of tiles.
    /// </summary>
    private void OnCategoriesChanged()
    {
        UpdateSections();
        SettingsChanged?.Invoke();
    }

    /// <summary>
    /// Rebuilds the dashboard categories from the tiles.
    /// </summary>
    private void UpdateSections()
    {
        bool hasCategories = _categories.Count > 0;

        Sections.Clear();
        foreach (string name in _categories.Prepend(string.Empty))
        {
            Sections.Add(new DashboardSectionViewModel(name,
                name.Length > 0 ? name : LanguageResources.DashboardUncategorized,
                hasCategories,
                Tiles.Where(tile => tile.Category == name).ToList()));
        }
    }

    /// <summary>
    /// Occurs when a sensor leaves its limits. The argument is the text of the warning.
    /// </summary>
    public event Action<string> LimitExceeded;

    /// <summary>
    /// Gets the sensors that are outside their limits as one line of text, or null if none is.
    /// </summary>
    public string LimitWarning
    {
        get { return _limitWarning; }
        private set { SetProperty(ref _limitWarning, value); }
    }

    /// <summary>
    /// Gets or sets whether sensors without a limit of their own warn at the limits that their hardware reports.
    /// </summary>
    public bool IsAutomaticLimitEnabled
    {
        get { return _isAutomaticLimitEnabled; }
        set
        {
            if (SetProperty(ref _isAutomaticLimitEnabled, value))
            {
                UpdateLimits(CollectSensors());
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets whether a limit can be set for a node: for sensors whose value is shown in the unit it is measured in.
    /// </summary>
    /// <param name="node">The node to check.</param>
    /// <returns>True if a limit can be set.</returns>
    public static bool CanSetLimit(SensorTreeNodeViewModel node)
    {
        return node?.Kind == SensorTreeNodeKind.Sensor &&
               node.Snapshot.SensorType is not (null or LibreHardwareMonitor.Hardware.SensorType.Data or LibreHardwareMonitor.Hardware.SensorType.Throughput or LibreHardwareMonitor.Hardware.SensorType.TimeSpan or LibreHardwareMonitor.Hardware.SensorType.Health);
    }

    /// <summary>
    /// Gets a limit of a sensor as the number to edit, in the unit the value is shown in.
    /// </summary>
    /// <param name="node">The sensor.</param>
    /// <param name="low">True for the limit below which the sensor warns, false for the one above which it warns.</param>
    /// <returns>The limit, or an empty text if the sensor has none.</returns>
    public string GetLimitText(SensorTreeNodeViewModel node, bool low = false)
    {
        if (!(low ? _lowLimits : _limits).TryGetValue(node.Identifier, out float limit))
            return string.Empty;

        if (node.Snapshot.SensorType == LibreHardwareMonitor.Hardware.SensorType.Temperature && UseFahrenheit)
            limit = limit * 1.8f + (node.Snapshot.IsTemperatureDifference ? 0 : 32);

        return limit.ToString("0.###", CultureInfo.CurrentCulture);
    }

    /// <summary>
    /// Sets or removes a limit of a sensor.
    /// </summary>
    /// <param name="node">The sensor.</param>
    /// <param name="text">The limit in the unit the value is shown in, or an empty text for no limit.</param>
    /// <param name="low">True for the limit below which the sensor warns, false for the one above which it warns.</param>
    /// <returns>False if the text is not a number; the limit is unchanged then.</returns>
    public bool SetLimit(SensorTreeNodeViewModel node, string text, bool low = false)
    {
        if (!CanSetLimit(node))
            return false;

        Dictionary<string, float> limits = low ? _lowLimits : _limits;
        if (string.IsNullOrWhiteSpace(text))
        {
            limits.Remove(node.Identifier);
        }
        else if (float.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out float limit) && float.IsFinite(limit))
        {
            if (node.Snapshot.SensorType == LibreHardwareMonitor.Hardware.SensorType.Temperature && UseFahrenheit)
                limit = (limit - (node.Snapshot.IsTemperatureDifference ? 0 : 32)) / 1.8f;

            limits[node.Identifier] = limit;
        }
        else
        {
            return false;
        }

        // A changed limit warns again if the value is beyond it; the other direction keeps its state.
        if (_outsideLimit.TryGetValue(node.Identifier, out bool above) && above != low)
            _outsideLimit.Remove(node.Identifier);

        UpdateLimits(CollectSensors());
        SettingsChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// Gets the limits that the hardware of a sensor reports, such as "above 70 °C", or null if it reports none.
    /// </summary>
    /// <param name="node">The sensor.</param>
    /// <returns>The limits as text, or null.</returns>
    public static string GetAutomaticLimitText(SensorTreeNodeViewModel node)
    {
        return node?.Kind == SensorTreeNodeKind.Sensor ? GetLimitText(node.Snapshot, node.Snapshot.LowLimit, node.Snapshot.HighLimit) : null;
    }

    /// <summary>
    /// Formats a lower and an upper limit, such as "below 10.8 V, above 13.2 V".
    /// </summary>
    /// <param name="sensor">The sensor.</param>
    /// <param name="lowLimit">The lower limit in the unit of the raw value, if any.</param>
    /// <param name="highLimit">The upper limit in the unit of the raw value, if any.</param>
    /// <returns>The limits as text, or null if there are none.</returns>
    private static string GetLimitText(SensorTreeNodeSnapshot sensor, float? lowLimit, float? highLimit)
    {
        string low = lowLimit is { } lowValue ? FormatLimit(LanguageResources.LimitBelowFormat, sensor, lowValue) : null;
        string high = highLimit is { } highValue ? FormatLimit(LanguageResources.LimitAboveFormat, sensor, highValue) : null;

        return low == null || high == null ? low ?? high : low + ", " + high;
    }

    /// <summary>
    /// Gets whether a sensor warns at the limits of its hardware where it has no limit of its own.
    /// </summary>
    /// <param name="node">The sensor.</param>
    /// <returns>False if the warnings are switched off for the sensor.</returns>
    public bool IsAutomaticLimitOn(SensorTreeNodeViewModel node)
    {
        return node != null && !_automaticLimitsOff.Contains(node.Identifier);
    }

    /// <summary>
    /// Switches the warnings at the limits of its hardware on or off for one sensor.
    /// </summary>
    /// <param name="node">The sensor.</param>
    /// <param name="on">Whether the sensor warns at the limits of its hardware.</param>
    public void SetAutomaticLimit(SensorTreeNodeViewModel node, bool on)
    {
        if (node?.Kind != SensorTreeNodeKind.Sensor || (on ? !_automaticLimitsOff.Remove(node.Identifier) : !_automaticLimitsOff.Add(node.Identifier)))
            return;

        UpdateLimits(CollectSensors());
        SettingsChanged?.Invoke();
    }

    /// <summary>
    /// Formats a limit with its direction, such as "above 70 °C".
    /// </summary>
    /// <param name="format">The format with the direction.</param>
    /// <param name="sensor">The sensor.</param>
    /// <param name="limit">The limit in the unit of the raw value.</param>
    /// <returns>The formatted limit.</returns>
    private static string FormatLimit(string format, SensorTreeNodeSnapshot sensor, float limit)
    {
        return string.Format(CultureInfo.CurrentCulture, format, Formatting.SensorValueFormatter.Format(sensor.SensorType, limit, sensor.IsTemperatureDifference));
    }

    /// <summary>
    /// Compares the sensors with their limits: the limits set for a sensor and, where it has none of its own, the
    /// limits its hardware reports, unless those are switched off or the sensor is hidden. A sensor that leaves its
    /// limits warns once, and again only after it came back clearly within the limit it crossed, so a value at a limit
    /// does not warn with every reading. Sensors that leave their limits at the same time share one warning.
    /// </summary>
    private void UpdateLimits(Dictionary<string, (SensorTreeNodeSnapshot Sensor, string Hardware)> sensors)
    {
        List<string> warnings = [];
        List<string> newWarnings = [];

        // A sensor that is gone, such as an unplugged drive, starts over and warns again when it is back. One that only
        // missed a reading keeps its state, or a device that fails now and then would warn again and again.
        foreach (string identifier in _outsideLimit.Keys.Where(identifier => !sensors.ContainsKey(identifier)).ToList())
            _outsideLimit.Remove(identifier);

        foreach ((string identifier, (SensorTreeNodeSnapshot sensor, string hardware)) in sensors)
        {
            if (sensor.Value is not { } value)
                continue;

            bool automatic = IsAutomaticLimitEnabled && !_automaticLimitsOff.Contains(identifier) && !_hiddenSensors.Contains(identifier);
            float? high = _limits.TryGetValue(identifier, out float ownHigh) ? ownHigh : automatic ? sensor.HighLimit : null;
            float? low = _lowLimits.TryGetValue(identifier, out float ownLow) ? ownLow : automatic ? sensor.LowLimit : null;

            bool? outside = value > high ? true : value < low ? false : null;
            if (outside is { } above)
            {
                string warning = string.Format(CultureInfo.CurrentCulture,
                    LanguageResources.LimitItemFormat,
                    hardware + " " + sensor.Name,
                    Formatting.SensorValueFormatter.Format(sensor.SensorType, value, sensor.IsTemperatureDifference),
                    above
                        ? FormatLimit(LanguageResources.LimitAboveFormat, sensor, high.Value)
                        : FormatLimit(LanguageResources.LimitBelowFormat, sensor, low.Value));

                warnings.Add(warning);
                if (!_outsideLimit.TryGetValue(identifier, out bool wasAbove) || wasAbove != above)
                {
                    _outsideLimit[identifier] = above;
                    newWarnings.Add(warning);
                }
            }
            else if (_outsideLimit.TryGetValue(identifier, out bool crossedAbove))
            {
                // Clearly back within the limit it crossed, or that limit is gone: the next crossing warns again. A limit
                // of 0 has no margin, so a value back at it is enough.
                float? crossed = crossedAbove ? high : low;
                if (crossed is not { } limit || (crossedAbove ? value <= limit - Math.Abs(limit) * 0.03f : value >= limit + Math.Abs(limit) * 0.03f))
                    _outsideLimit.Remove(identifier);
            }
        }

        LimitWarning = warnings.Count == 0 ? null : string.Format(CultureInfo.CurrentCulture, LanguageResources.LimitWarningFormat, string.Join(", ", warnings));
        if (newWarnings.Count > 0)
            LimitExceeded?.Invoke(string.Format(CultureInfo.CurrentCulture, LanguageResources.LimitWarningFormat, string.Join(", ", newWarnings)));
    }

    /// <summary>
    /// Gets the sensors of the latest snapshot by identifier, each with the name of its hardware.
    /// </summary>
    private Dictionary<string, (SensorTreeNodeSnapshot Sensor, string Hardware)> CollectSensors()
    {
        Dictionary<string, (SensorTreeNodeSnapshot Sensor, string Hardware)> sensors = new();
        if (_snapshot == null)
            return sensors;

        void Collect(SensorTreeNodeSnapshot node, string hardware)
        {
            if (node.Kind == SensorTreeNodeKind.Hardware)
                hardware = node.Name;

            if (node.Kind == SensorTreeNodeKind.Sensor)
                sensors.TryAdd(node.Identifier, (node, hardware));

            foreach (SensorTreeNodeSnapshot child in node.Children)
                Collect(child, hardware);
        }

        foreach (SensorTreeNodeSnapshot root in _snapshot.Roots)
            Collect(root, null);

        return sensors;
    }

    /// <summary>
    /// Shows the latest readings on the dashboard tiles and compares the sensors with their limits.
    /// </summary>
    private void UpdateDashboard()
    {
        if (_snapshot == null || Tiles.Count == 0 && _limits.Count == 0 && _lowLimits.Count == 0 && !IsAutomaticLimitEnabled)
            return;

        Dictionary<string, (SensorTreeNodeSnapshot Sensor, string Hardware)> sensors = CollectSensors();
        UpdateLimits(sensors);

        foreach (DashboardTileViewModel tile in Tiles)
        {
            if (sensors.TryGetValue(tile.Identifier, out (SensorTreeNodeSnapshot Sensor, string Hardware) found))
                tile.Update(found.Sensor, found.Hardware);
            else
                tile.Update(null, null);
        }
    }

    /// <summary>
    /// Gets or sets whether an icon in the notification area shows sensor values in its tooltip.
    /// </summary>
    public bool IsTrayIconEnabled
    {
        get { return _isTrayIconEnabled; }
        set
        {
            if (SetProperty(ref _isTrayIconEnabled, value))
            {
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets or sets whether minimizing hides the window to the notification area.
    /// </summary>
    public bool IsMinimizeToTray
    {
        get { return _isMinimizeToTray; }
        set
        {
            if (SetProperty(ref _isMinimizeToTray, value))
            {
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets or sets whether closing the window minimizes it instead of ending the app.
    /// </summary>
    public bool IsMinimizeOnClose
    {
        get { return _isMinimizeOnClose; }
        set
        {
            if (SetProperty(ref _isMinimizeOnClose, value))
            {
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets whether the tooltip of the notification area icon is set to show every one of the given sensors.
    /// </summary>
    /// <param name="nodes">The sensors.</param>
    /// <returns>True if each sensor is chosen for the tooltip.</returns>
    public bool IsInTrayTooltip(IEnumerable<SensorTreeNodeViewModel> nodes)
    {
        return nodes.All(node => _trayTooltipSensors.Contains(node.Identifier));
    }

    /// <summary>
    /// Chooses sensors for the tooltip of the notification area icon or removes them. Without any chosen sensor the
    /// tooltip shows the pinned sensors.
    /// </summary>
    /// <param name="nodes">The sensors; other nodes are left out.</param>
    /// <param name="isShown">True to show the sensors in the tooltip, false to remove them.</param>
    public void SetInTrayTooltip(IEnumerable<SensorTreeNodeViewModel> nodes, bool isShown)
    {
        foreach (SensorTreeNodeViewModel node in nodes.Where(node => node.Kind == SensorTreeNodeKind.Sensor))
        {
            if (!isShown)
                _trayTooltipSensors.Remove(node.Identifier);
            else if (!_trayTooltipSensors.Contains(node.Identifier))
                _trayTooltipSensors.Add(node.Identifier);
        }

        SettingsChanged?.Invoke();
    }

    /// <summary>
    /// Gets the sensors chosen for the tooltip of the notification area icon, in the order the tooltip shows them.
    /// Sensors that are not present keep their identifier as name.
    /// </summary>
    /// <returns>The chosen sensors.</returns>
    public IReadOnlyList<TrayTooltipSensor> GetTrayTooltipSensors()
    {
        Dictionary<string, (SensorTreeNodeSnapshot Sensor, string Hardware)> sensors = CollectSensors();
        return _trayTooltipSensors.Select(identifier => sensors.TryGetValue(identifier, out (SensorTreeNodeSnapshot Sensor, string Hardware) found)
                ? new TrayTooltipSensor(identifier, found.Sensor.Name, found.Hardware)
                : new TrayTooltipSensor(identifier, identifier, null))
            .ToList();
    }

    /// <summary>
    /// Moves a sensor of the tooltip of the notification area icon one place up or down.
    /// </summary>
    /// <param name="identifier">The sensor.</param>
    /// <param name="offset">-1 to move it up, 1 to move it down.</param>
    public void MoveInTrayTooltip(string identifier, int offset)
    {
        int index = _trayTooltipSensors.IndexOf(identifier);
        int target = index + offset;
        if (index < 0 || target < 0 || target >= _trayTooltipSensors.Count)
            return;

        (_trayTooltipSensors[index], _trayTooltipSensors[target]) = (_trayTooltipSensors[target], _trayTooltipSensors[index]);
        SettingsChanged?.Invoke();
    }

    /// <summary>
    /// Removes sensors from the tooltip of the notification area icon. Without any chosen sensor the tooltip shows the
    /// pinned sensors.
    /// </summary>
    /// <param name="identifiers">The sensors; all of them when null.</param>
    public void RemoveFromTrayTooltip(IEnumerable<string> identifiers)
    {
        if (identifiers == null)
            _trayTooltipSensors.Clear();
        else
            _trayTooltipSensors.RemoveAll(identifiers.Contains);

        SettingsChanged?.Invoke();
    }

    /// <summary>
    /// Gets a short text with sensor values for the tooltip of the notification area icon, one line per sensor: the
    /// sensors chosen for it in the chosen order, or else the pinned sensors in the order of the dashboard.
    /// Sensors that are not present are left out.
    /// </summary>
    /// <param name="maxLength">The maximum length; Windows cuts tooltips of notification icons at 127 characters.</param>
    /// <returns>The text, or the application name if there is no value to show.</returns>
    public string GetTrayText(int maxLength = 127)
    {
        Dictionary<string, (SensorTreeNodeSnapshot Sensor, string Hardware)> sensors = CollectSensors();
        IEnumerable<string> identifiers = _trayTooltipSensors.Count > 0
            ? _trayTooltipSensors.Where(sensors.ContainsKey)
            : Tiles.Select(tile => tile.Identifier).Where(sensors.ContainsKey);
        List<string> lines = identifiers.Select(identifier => sensors[identifier].Sensor)
            .Select(sensor => sensor.Name + ": " + Formatting.SensorValueFormatter.Format(sensor.SensorType, sensor.Value, sensor.IsTemperatureDifference))
            .ToList();

        if (lines.Count == 0)
            return LanguageResources.ApplicationTitle;

        // Only whole lines, so no value is cut, and an ellipsis tells that more sensors are chosen than fit.
        string text = string.Join("\n", lines);
        for (int count = lines.Count - 1; text.Length > maxLength && count > 0; count--)
            text = string.Join("\n", lines.Take(count)) + "\n\u2026";

        return text.Length <= maxLength ? text : text.Substring(0, maxLength - 1) + "\u2026";
    }

    /// <summary>
    /// Gets or sets whether temperatures are shown in degrees Fahrenheit. The web server keeps Celsius like the raw values.
    /// </summary>
    public bool UseFahrenheit
    {
        get { return Formatting.SensorValueFormatter.UseFahrenheit; }
        set
        {
            if (Formatting.SensorValueFormatter.UseFahrenheit != value)
            {
                Formatting.SensorValueFormatter.UseFahrenheit = value;
                OnPropertyChanged();
                UpdateTree();
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets or sets whether the gadget with the pinned sensors is shown.
    /// </summary>
    public bool IsGadgetVisible
    {
        get { return _isGadgetVisible; }
        set
        {
            if (SetProperty(ref _isGadgetVisible, value))
            {
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets or sets the screen position of the gadget, or null to let the system place it. Stored with the next settings change.
    /// </summary>
    public (int X, int Y)? GadgetPosition { get; set; }

    /// <summary>
    /// Gets or sets the screen position of the main window in pixels while it is neither maximized nor minimized, or
    /// null to center it. The window keeps it up to date.
    /// </summary>
    public (int X, int Y)? WindowPosition { get; set; }

    /// <summary>
    /// Gets or sets the size of the main window while it is neither maximized nor minimized, or null for the default
    /// size. The window keeps it up to date.
    /// </summary>
    public (double Width, double Height)? WindowSize { get; set; }

    /// <summary>
    /// Gets or sets whether the main window is maximized. The window keeps it up to date.
    /// </summary>
    public bool IsWindowMaximized { get; set; }

    /// <summary>
    /// Gets the widths that the user gave the sensor tree columns, by column: Sensor, Value, Min, Max or Average. Each is
    /// "Auto", a width in pixels such as "120" or a share of the tree width such as "1.5*". The window keeps them up to date.
    /// </summary>
    public Dictionary<string, string> ColumnWidths { get; } = [];

    /// <summary>
    /// The hidden value columns of the sensor tree: Value, Min, Max or Average.
    /// </summary>
    private readonly HashSet<string> _hiddenColumns = [];

    /// <summary>
    /// Gets or sets whether the sensor tree shows the current values.
    /// </summary>
    public bool ShowValueColumn
    {
        get { return IsColumnVisible("Value"); }
        set { SetColumnVisible("Value", value); }
    }

    /// <summary>
    /// Gets or sets whether the sensor tree shows the minimum values.
    /// </summary>
    public bool ShowMinColumn
    {
        get { return IsColumnVisible("Min"); }
        set { SetColumnVisible("Min", value); }
    }

    /// <summary>
    /// Gets or sets whether the sensor tree shows the maximum values.
    /// </summary>
    public bool ShowMaxColumn
    {
        get { return IsColumnVisible("Max"); }
        set { SetColumnVisible("Max", value); }
    }

    /// <summary>
    /// Gets or sets whether the sensor tree shows the average values.
    /// </summary>
    public bool ShowAverageColumn
    {
        get { return IsColumnVisible("Average"); }
        set { SetColumnVisible("Average", value); }
    }

    /// <summary>
    /// Gets whether a column of the sensor tree is shown.
    /// </summary>
    /// <param name="column">The column: Sensor, Value, Min, Max or Average.</param>
    /// <returns>False if the user hid the column.</returns>
    public bool IsColumnVisible(string column)
    {
        return !_hiddenColumns.Contains(column);
    }

    /// <summary>
    /// Shows or hides a value column of the sensor tree.
    /// </summary>
    /// <param name="column">The column: Value, Min, Max or Average.</param>
    /// <param name="visible">Whether the column is shown.</param>
    /// <param name="propertyName">The property that changes with it.</param>
    private void SetColumnVisible(string column, bool visible, [System.Runtime.CompilerServices.CallerMemberName] string propertyName = null)
    {
        if (visible ? _hiddenColumns.Remove(column) : _hiddenColumns.Add(column))
        {
            OnPropertyChanged(propertyName);
            SettingsChanged?.Invoke();
        }
    }

    /// <summary>
    /// Gets or sets whether the pinned sensors are written to CSV files.
    /// </summary>
    public bool IsLoggingEnabled
    {
        get { return _isLoggingEnabled; }
        set
        {
            if (SetProperty(ref _isLoggingEnabled, value))
            {
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets the folder for the CSV files when none is chosen.
    /// </summary>
    public static string DefaultLogDirectory { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "LibreHardwareMonitor", "Logs");

    /// <summary>
    /// Gets or sets the chosen folder for the CSV files, or null for <see cref="DefaultLogDirectory" />.
    /// </summary>
    public string LogDirectory
    {
        get { return _logDirectory; }
        set
        {
            if (SetProperty(ref _logDirectory, string.IsNullOrWhiteSpace(value) ? null : value))
            {
                OnPropertyChanged(nameof(CurrentLogDirectory));
                OnPropertyChanged(nameof(HasCustomLogDirectory));
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets the folder the CSV files are written to.
    /// </summary>
    public string CurrentLogDirectory => _logDirectory ?? DefaultLogDirectory;

    /// <summary>
    /// Gets whether a folder other than the default is chosen.
    /// </summary>
    public bool HasCustomLogDirectory => _logDirectory != null;

    /// <summary>
    /// Gets the latest readings of the pinned sensors in dashboard order, for the CSV log.
    /// </summary>
    /// <returns>The identifier, name and value of each pinned sensor that is present.</returns>
    public IReadOnlyList<(string Identifier, string Name, float? Value)> GetPinnedReadings()
    {
        if (_snapshot == null || Tiles.Count == 0)
            return [];

        Dictionary<string, SensorTreeNodeSnapshot> sensors = new();

        void Collect(SensorTreeNodeSnapshot node)
        {
            if (node.Kind == SensorTreeNodeKind.Sensor)
                sensors.TryAdd(node.Identifier, node);

            foreach (SensorTreeNodeSnapshot child in node.Children)
                Collect(child);
        }

        foreach (SensorTreeNodeSnapshot root in _snapshot.Roots)
            Collect(root);

        return Tiles.Where(tile => sensors.ContainsKey(tile.Identifier))
                    .Select(tile => (tile.Identifier, sensors[tile.Identifier].Name, sensors[tile.Identifier].Value))
                    .ToList();
    }

    /// <summary>
    /// Gets or sets whether the web server with data.json runs.
    /// </summary>
    public bool IsWebServerEnabled
    {
        get { return _isWebServerEnabled; }
        set
        {
            if (SetProperty(ref _isWebServerEnabled, value))
            {
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets or sets whether the web server accepts only requests from this computer.
    /// </summary>
    public bool IsWebServerLocalOnly
    {
        get { return _isWebServerLocalOnly; }
        set
        {
            if (SetProperty(ref _isWebServerLocalOnly, value))
            {
                SettingsChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Gets or sets the TCP port of the web server, from 1 to 65535.
    /// </summary>
    public int WebServerPort
    {
        get { return _webServerPort; }
        set
        {
            if (value is > 0 and < 65536 && SetProperty(ref _webServerPort, value))
                SettingsChanged?.Invoke();
        }
    }

    /// <summary>
    /// Gets or sets whether the web server asks for a user name and password.
    /// </summary>
    public bool IsWebServerSignInEnabled
    {
        get { return _isWebServerSignInEnabled; }
        set
        {
            if (SetProperty(ref _isWebServerSignInEnabled, value))
                SettingsChanged?.Invoke();
        }
    }

    /// <summary>
    /// Gets or sets the user name for the web server. A colon ends the user name in HTTP Basic sign-in, so it is left out.
    /// </summary>
    public string WebServerUserName
    {
        get { return _webServerUserName; }
        set
        {
            if (SetProperty(ref _webServerUserName, value?.Replace(":", string.Empty) ?? string.Empty))
                SettingsChanged?.Invoke();
        }
    }

    /// <summary>
    /// Gets the salted hash of the web server password, or null when none is set.
    /// </summary>
    public string WebServerPasswordHash => _webServerPasswordHash;

    /// <summary>
    /// Gets whether a web server password is set.
    /// </summary>
    public bool HasWebServerPassword => !string.IsNullOrEmpty(_webServerPasswordHash);

    /// <summary>
    /// Stores a new web server password as a hash.
    /// </summary>
    /// <param name="password">The new password; an empty one is ignored.</param>
    public void SetWebServerPassword(string password)
    {
        if (string.IsNullOrEmpty(password))
            return;

        _webServerPasswordHash = WebServerPassword.Hash(password);
        OnPropertyChanged(nameof(HasWebServerPassword));
        SettingsChanged?.Invoke();
    }

    /// <summary>
    /// Gets or sets the address of data.json or why the web server could not start.
    /// </summary>
    public string WebServerStatus
    {
        get { return _webServerStatus; }
        set { SetProperty(ref _webServerStatus, value); }
    }

    /// <summary>
    /// Gets or sets the width of the details pane beside the tree. The window stores it when the user finishes dragging.
    /// </summary>
    public double DetailsWidth { get; set; } = MainWindowDefaults.DetailsWidth;

    /// <summary>
    /// Stores the current view choices, for example after the details pane was resized.
    /// </summary>
    public void SaveSettings()
    {
        SettingsChanged?.Invoke();
    }

    /// <summary>
    /// Gets the latest localized monitoring status.
    /// </summary>
    public string Status
    {
        get { return _status; }
        private set { SetProperty(ref _status, value); }
    }

    /// <summary>
    /// Gets whether the window still waits for the first sensor readings, which ends with them or with an error.
    /// </summary>
    public bool IsLoading
    {
        get { return _isLoading; }
        private set { SetProperty(ref _isLoading, value); }
    }

    /// <summary>
    /// Gets or sets a warning about missing hardware access, or null if sensors can be read.
    /// </summary>
    public string HardwareWarning
    {
        get { return _hardwareWarning; }
        set { SetProperty(ref _hardwareWarning, value); }
    }

    /// <summary>
    /// Gets or sets the caption of the button that installs or updates PawnIO, or null to hide it.
    /// </summary>
    public string PawnIoAction
    {
        get { return _pawnIoAction; }
        set { SetProperty(ref _pawnIoAction, value); }
    }

    /// <summary>
    /// Gets or sets whether the PawnIO setup is being downloaded or runs.
    /// </summary>
    public bool IsInstallingPawnIo
    {
        get { return _isInstallingPawnIo; }
        set { SetProperty(ref _isInstallingPawnIo, value); }
    }

    /// <summary>
    /// Applies a new sensor snapshot while preserving existing node state.
    /// </summary>
    /// <param name="snapshot">The latest sensor tree snapshot.</param>
    public void Apply(SensorTreeSnapshot snapshot)
    {
        _snapshot = snapshot;
        UpdateDrives();
        Mapping.Record(snapshot);
        RecordHistories(snapshot);
        UpdateTree();
        UpdateSelectedHistory();
        UpdateDashboard();

        string format = snapshot.Roots.Count > 0 && snapshot.Roots[0].Children.Count == 0
            ? LanguageResources.StatusUpdatedNoHardwareFormat
            : LanguageResources.StatusUpdatedFormat;

        CultureInfo systemCulture = AppCulture.SystemFormattingCulture;

        Status = string.Format(systemCulture, format, snapshot.Updated.ToString("T", systemCulture));
        IsLoading = false;
    }

    /// <summary>
    /// Displays a localized monitoring failure with the underlying error detail.
    /// </summary>
    /// <param name="message">The error detail supplied by hardware monitoring.</param>
    public void ShowError(string message)
    {
        Status = string.Format(CultureInfo.CurrentCulture, LanguageResources.StatusMonitoringUnavailableFormat, message);
        IsLoading = false;
    }

    /// <summary>
    /// Updates the visible tree from the latest snapshot.
    /// </summary>
    private void UpdateTree()
    {
        if (_snapshot != null)
        {
            IReadOnlyList<SensorTreeNodeSnapshot> roots = SensorTreeGrouping.GetRoots(_snapshot, SelectedGrouping.Grouping);

            SensorTreeReconciler.Reconcile(Hardware, SensorTreeFilter.Apply(roots, FilterText, IsSortedByName ? SensorSortOrder.Name : SensorSortOrder.Default, ShowHidden ? null : _hiddenSensors, _groupSortOrders, ShowHidden));
            MarkHidden(Hardware);
            SetCaptions(Hardware);
            UpdateDetails();
            Updated?.Invoke();

            if (SyncExpansion(Hardware))
                SettingsChanged?.Invoke();

            UpdateIsAnyCollapsed();
        }
    }

    /// <summary>
    /// Updates whether any node of the tree is collapsed.
    /// </summary>
    private void UpdateIsAnyCollapsed()
    {
        IsAnyCollapsed = Hardware.Any(node => !node.IsFullyExpanded());
    }

    /// <summary>
    /// Gives new nodes the state the user left them in, and remembers the nodes the user expanded or collapsed since.
    /// </summary>
    /// <param name="nodes">The nodes to go through, with everything below them.</param>
    /// <returns>True if the remembered states changed.</returns>
    private bool SyncExpansion(IEnumerable<SensorTreeNodeViewModel> nodes)
    {
        bool changed = false;

        foreach (SensorTreeNodeViewModel node in nodes)
        {
            if (node.Children.Count == 0)
                continue;

            if (!node.IsExpansionRestored)
            {
                node.IsExpansionRestored = true;
                if (_expandedNodes.TryGetValue(node.Identifier, out bool expanded))
                    node.IsExpanded = expanded;
            }
            else if (node.IsExpanded == node.IsExpandedByDefault)
            {
                changed |= _expandedNodes.Remove(node.Identifier);
            }
            else if (!_expandedNodes.TryGetValue(node.Identifier, out bool stored) || stored != node.IsExpanded)
            {
                _expandedNodes[node.Identifier] = node.IsExpanded;
                changed = true;
            }

            changed |= SyncExpansion(node.Children);
        }

        return changed;
    }

    /// <summary>
    /// Updates the details of the selected node.
    /// </summary>
    private void UpdateDetails()
    {
        List<DetailViewModel> details = [];
        SensorTreeNodeSnapshot smartDrive = null;
        SensorTreeNodeSnapshot selectedHardware = null;

        if (SelectedNode != null && TryFindHardware(Hardware, null, out SensorTreeNodeSnapshot hardware))
        {
            smartDrive = new[] { SelectedNode.Snapshot, hardware }.FirstOrDefault(HasSmart);
            selectedHardware = hardware;
            AddDetails(details, SelectedNode.Snapshot);

            if (hardware != null && hardware != SelectedNode.Snapshot)
            {
                AddDetails(details, hardware);
            }
        }

        if (!details.SequenceEqual(Details))
        {
            Details = details;
        }

        List<SummaryCardViewModel> summaries = [];

        if (SelectedNode == null)
        {
            foreach (SensorTreeNodeViewModel root in Hardware)
                AddSummaries(summaries, root.Snapshot);
        }
        else if (SelectedNode.Kind == SensorTreeNodeKind.Category)
        {
            AddCategorySummary(summaries, SelectedNode);
        }
        else if (SelectedNode.Kind != SensorTreeNodeKind.Sensor)
        {
            AddSummaries(summaries, SelectedNode.Snapshot);
        }

        if (summaries.Count != Summaries.Count || summaries.Where((card, index) => card.Title != Summaries[index].Title || !card.Rows.SequenceEqual(Summaries[index].Rows)).Any())
        {
            Summaries = summaries;
        }

        HasMemoryDetails = SelectedNode != null && (MemoryTable.HasMemoryDetails(SelectedNode.Snapshot) || MemoryTable.HasMemoryDetails(selectedHardware));
        SmartIdentifier = smartDrive?.Identifier;
        SmartVerdict = smartDrive != null && _drives.TryGetValue(smartDrive.Identifier, out var known) ? known.Verdict : null;

        static bool HasSmart(SensorTreeNodeSnapshot node) =>
            node is { Kind: SensorTreeNodeKind.Hardware, Properties: not null } && node.Properties.Keys.Any(IsSmart);
    }

    /// <summary>
    /// Adds the summary of a device, or of each device below the computer or a group. The chips of a device, such as
    /// those of the mainboard, are part of its summary.
    /// </summary>
    /// <param name="summaries">The list to fill.</param>
    /// <param name="node">The node as the tree shows it.</param>
    private void AddSummaries(List<SummaryCardViewModel> summaries, SensorTreeNodeSnapshot node)
    {
        // The tree may be filtered or grouped by sensor type; the summary uses each device as the hardware view has it.
        SensorTreeNodeSnapshot original = _snapshot == null ? null : HardwareSummary.Find(_snapshot.Roots, GetHardwareIdentifier(node.Identifier));

        if (node.Kind == SensorTreeNodeKind.Computer && original != null)
            node = original;

        if (node.Kind is SensorTreeNodeKind.Computer or SensorTreeNodeKind.Group)
        {
            foreach (SensorTreeNodeSnapshot child in node.Children)
                AddSummaries(summaries, child);
        }
        else if (node.Kind == SensorTreeNodeKind.Hardware)
        {
            node = original ?? node;
            List<DetailViewModel> rows = [.. HardwareSummary.GetRows(node)];

            if (_drives.TryGetValue(node.Identifier, out var drive) && drive.Verdict != null)
                rows.Insert(0, new DetailViewModel(LanguageResources.SummaryHealth, drive.Verdict.Title));

            if (rows.Count > 0)
                summaries.Add(new SummaryCardViewModel(node.Name, rows));
        }
    }

    /// <summary>
    /// Adds the overview of a sensor type: its highest and lowest reading, the highest reading of each device and the
    /// sensors outside their limits. Hidden sensors count only while they are shown. Only types whose readings compare
    /// with each other get one: 12 V next to 1 V or operating hours next to a factor say nothing.
    /// </summary>
    /// <param name="summaries">The list to fill.</param>
    /// <param name="category">The category as the tree shows it.</param>
    private void AddCategorySummary(List<SummaryCardViewModel> summaries, SensorTreeNodeViewModel category)
    {
        if (category.Snapshot.SensorType is not (SensorType.Temperature or SensorType.Load or SensorType.Clock or SensorType.Fan or SensorType.Power or SensorType.Throughput))
            return;

        List<(SensorTreeNodeViewModel Sensor, string Hardware)> sensors = [];
        Collect(category, null);

        if (sensors.Count == 0)
            return;

        // The sensor and its device go on the left, where a long name is cut short, and only the value on the right.
        List<DetailViewModel> rows =
        [
            Heading(LanguageResources.CategoryHighest),
            Row(sensors.MaxBy(s => s.Sensor.Snapshot.Value)),
            Heading(LanguageResources.CategoryLowest),
            Row(sensors.MinBy(s => s.Sensor.Snapshot.Value))
        ];

        // Devices that never showed more than 0 since the start or the last reset, such as idle network adapters, are left
        // out; a stopped fan shows as the lowest. The maximum keeps a device from coming and going with tiny readings.
        List<IGrouping<string, (SensorTreeNodeViewModel Sensor, string Hardware)>> devices = [.. sensors.GroupBy(s => s.Hardware)];
        if (devices.Count > 1)
        {
            string zero = Formatting.SensorValueFormatter.Format(category.Snapshot.SensorType, 0);
            rows.Add(Heading(LanguageResources.CategoryDevices));
            rows.AddRange(devices.Where(device => device.Any(s => Formatting.SensorValueFormatter.Format(s.Sensor.Snapshot.SensorType, s.Sensor.Snapshot.Max, s.Sensor.Snapshot.IsTemperatureDifference) != zero))
                                 .Select(device => new DetailViewModel(device.Key, Format(device.MaxBy(s => s.Sensor.Snapshot.Value).Sensor))));
        }

        List<DetailViewModel> outside = [.. sensors.Where(s => _outsideLimit.ContainsKey(s.Sensor.Identifier)).Select(Row)];
        rows.Add(Heading(LanguageResources.CategoryLimits));
        rows.AddRange(outside.Count > 0 ? outside : [new(LanguageResources.CategoryLimitsKept, string.Empty)]);

        summaries.Add(new SummaryCardViewModel(category.Name, rows));

        void Collect(SensorTreeNodeViewModel node, string hardware)
        {
            foreach (SensorTreeNodeViewModel child in node.Children)
            {
                if (child.Kind != SensorTreeNodeKind.Sensor)
                    Collect(child, child.Kind == SensorTreeNodeKind.Hardware ? child.Name : hardware);
                else if (child.Snapshot.Value.HasValue && (ShowHidden || !child.IsHidden) && !IsLimit(child.Snapshot))
                    sensors.Add((child, hardware));
            }
        }

        // Drives report the temperatures they warn and fail at as sensors; those are limits, not readings.
        static bool IsLimit(SensorTreeNodeSnapshot sensor) =>
            sensor.SensorType == SensorType.Temperature && sensor.DefaultName is "Warning Temperature" or "Critical Temperature";

        static string Format(SensorTreeNodeViewModel sensor) =>
            Formatting.SensorValueFormatter.Format(sensor.Snapshot.SensorType, sensor.Snapshot.Value, sensor.Snapshot.IsTemperatureDifference);

        static DetailViewModel Heading(string text) => new(text, string.Empty, IsHeading: true);

        static DetailViewModel Row((SensorTreeNodeViewModel Sensor, string Hardware) s) =>
            new(s.Hardware == null ? s.Sensor.Name : s.Sensor.Name + ", " + s.Hardware, Format(s.Sensor));
    }

    /// <summary>
    /// Gets the identifier a device has in the hardware view. Grouped by sensor type, a device below a category is
    /// named "type/", its identifier and the sensor type.
    /// </summary>
    private static string GetHardwareIdentifier(string identifier) =>
        identifier.StartsWith("type/", StringComparison.Ordinal) && identifier.LastIndexOf('/') is var end and > 5
            ? identifier[5..end]
            : identifier;

    /// <summary>
    /// Gets whether a hardware property is a SMART attribute. Those have their own window instead of the details.
    /// </summary>
    private static bool IsSmart(string property) => property.StartsWith(SmartTable.PropertyPrefix, StringComparison.Ordinal);

    /// <summary>
    /// Searches the selected node and the closest hardware that contains it.
    /// </summary>
    /// <param name="nodes">The nodes to search.</param>
    /// <param name="parent">The closest hardware above the nodes.</param>
    /// <param name="hardware">The closest hardware of the selected node, if any.</param>
    /// <returns>True if the selected node was found.</returns>
    private bool TryFindHardware(IEnumerable<SensorTreeNodeViewModel> nodes,
        SensorTreeNodeSnapshot parent,
        out SensorTreeNodeSnapshot hardware)
    {
        foreach (SensorTreeNodeViewModel node in nodes)
        {
            hardware = node.Kind == SensorTreeNodeKind.Hardware ? node.Snapshot : parent;

            if (node == SelectedNode || TryFindHardware(node.Children, hardware, out hardware))
            {
                return true;
            }
        }

        hardware = null;

        return false;
    }

    /// <summary>
    /// Gets the name of the category a sensor is shown in, which can depend on its hardware, such as Multipliers on a CPU.
    /// </summary>
    /// <param name="identifier">The identifier of the sensor.</param>
    /// <returns>The category name, or null if the sensor is not in the latest readings.</returns>
    private string FindCategoryName(string identifier)
    {
        static string Find(IEnumerable<SensorTreeNodeSnapshot> nodes, string identifier)
        {
            foreach (SensorTreeNodeSnapshot node in nodes)
            {
                if (node.Kind == SensorTreeNodeKind.Category && node.Children.Any(child => child.Identifier == identifier))
                    return node.Name;

                if (Find(node.Children, identifier) is { } name)
                    return name;
            }

            return null;
        }

        return _snapshot == null ? null : Find(_snapshot.Roots, identifier);
    }

    /// <summary>
    /// Adds the details of a node.
    /// </summary>
    /// <param name="details">The list to fill.</param>
    /// <param name="node">The node to describe.</param>
    private void AddDetails(List<DetailViewModel> details, SensorTreeNodeSnapshot node)
    {
        switch (node.Kind)
        {
            case SensorTreeNodeKind.Hardware:
                details.Add(new DetailViewModel(LanguageResources.DetailHardware, node.Name));
                break;
            case SensorTreeNodeKind.Sensor:
                details.Add(new DetailViewModel(LanguageResources.DetailSensor, node.Name));
                details.Add(new DetailViewModel(LanguageResources.DetailCategory, FindCategoryName(node.Identifier) ?? SensorCategoryName.GetName(node.SensorType.Value)));
                details.Add(new DetailViewModel(LanguageResources.DetailIdentifier, node.Identifier));

                // The limits the hardware reports: the one the automatic warning uses and the critical one if it differs.
                if (GetLimitText(node, node.LowLimit, node.HighLimit) is { } limit)
                    details.Add(new DetailViewModel(LanguageResources.DetailAutomaticLimit, limit));

                if ((node.CriticalLowLimit != node.LowLimit || node.CriticalHighLimit != node.HighLimit) &&
                    GetLimitText(node, node.CriticalLowLimit, node.CriticalHighLimit) is { } criticalLimit)
                    details.Add(new DetailViewModel(LanguageResources.DetailCriticalLimit, criticalLimit));

                break;
        }

        if (node.Properties != null)
        {
            bool IsAdvanced(KeyValuePair<string, string> property) => AdvancedPropertyPrefixes.Any(prefix => property.Key.StartsWith(prefix, StringComparison.Ordinal));

            if (MemoryTable.GetSummary(node.Properties) is { } memory)
                details.Add(new DetailViewModel(LanguageResources.MemorySummary, memory));

            details.AddRange(node.Properties.Where(property => !IsAdvanced(property) && !IsSmart(property.Key) && !MemoryTable.IsTiming(property.Key) && (property.Key != "Health status" || !node.Properties.Keys.Any(IsSmart))).Select(property => new DetailViewModel(PropertyText.GetName(property.Key), PropertyText.GetValue(property.Key, property.Value))));

            details.AddRange(node.Properties.Where(IsAdvanced).Select((property, index) => new DetailViewModel(property.Key, property.Value, index == 0)));
        }
    }
}
