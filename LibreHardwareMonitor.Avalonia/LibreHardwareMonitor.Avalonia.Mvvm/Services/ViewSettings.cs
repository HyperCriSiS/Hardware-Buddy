// SPDX-License-Identifier: MPL-2.0

using System.Text.Json;
using System.Text.Json.Serialization;
using LibreHardwareMonitor.Avalonia.Monitoring.Models;

namespace LibreHardwareMonitor.Avalonia.Mvvm.Services;

/// <summary>
/// Default sizes of the main window.
/// </summary>
public static class MainWindowDefaults
{
    /// <summary>
    /// The default width of the details pane beside the tree.
    /// </summary>
    public const double DetailsWidth = 340;
}

/// <summary>
/// The view the main window shows after the start.
/// </summary>
public enum StartView
{
    /// <summary>
    /// The view that was shown when the program was closed.
    /// </summary>
    Last,

    /// <summary>
    /// The sensor tree.
    /// </summary>
    Sensors,

    /// <summary>
    /// The dashboard.
    /// </summary>
    Dashboard
}

/// <summary>
/// The design of the program.
/// </summary>
public enum AppTheme
{
    /// <summary>
    /// The Fluent colors, light or dark like the system.
    /// </summary>
    Classic,

    /// <summary>
    /// Blue-gray with gold accents.
    /// </summary>
    GoldenTimes
}

/// <summary>
/// Whether the design is shown light or dark.
/// </summary>
public enum AppThemeMode
{
    /// <summary>
    /// Light or dark like the system.
    /// </summary>
    System,

    /// <summary>
    /// Always light.
    /// </summary>
    Light,

    /// <summary>
    /// Always dark.
    /// </summary>
    Dark
}

/// <summary>
/// Holds the view choices that are kept between sessions.
/// </summary>
public sealed class ViewSettings
{
    /// <summary>
    /// Gets or sets the arrangement of the sensor tree.
    /// </summary>
    public SensorGrouping Grouping { get; set; }

    /// <summary>
    /// Gets or sets the order of the sensors.
    /// </summary>
    public SensorSortOrder SortOrder { get; set; }

    /// <summary>
    /// Gets or sets whether hidden sensors are shown.
    /// </summary>
    public bool ShowHidden { get; set; }

    /// <summary>
    /// Gets or sets whether the former switch Advanced values was on. Show hidden took it over: it is read to turn Show hidden on once and saved as false.
    /// </summary>
    public bool ShowAdvanced { get; set; }

    /// <summary>
    /// Gets or sets the width of the details pane beside the tree.
    /// </summary>
    public double DetailsWidth { get; set; } = MainWindowDefaults.DetailsWidth;

    /// <summary>
    /// Gets or sets whether the details pane is visible.
    /// </summary>
    public bool IsDetailsVisible { get; set; }

    /// <summary>
    /// Gets or sets whether the dashboard is shown instead of the sensor tree.
    /// </summary>
    public bool IsDashboardVisible { get; set; }

    /// <summary>
    /// Gets or sets the view shown after the start.
    /// </summary>
    public StartView StartView { get; set; }

    /// <summary>
    /// Gets or sets the design of the program.
    /// </summary>
    public AppTheme Theme { get; set; } = AppTheme.GoldenTimes;

    /// <summary>
    /// Gets or sets whether the design is shown light, dark or like the system.
    /// </summary>
    public AppThemeMode ThemeMode { get; set; }

    /// <summary>
    /// Gets or sets the culture name of the language of the app, such as de-DE, or null to follow Windows.
    /// </summary>
    public string Language { get; set; }

    /// <summary>
    /// Gets or sets the font family of the program, or null for the default.
    /// </summary>
    public string FontFamily { get; set; }

    /// <summary>
    /// Gets or sets the font size of the program, or 0 for the default.
    /// </summary>
    public double FontSize { get; set; }

    /// <summary>
    /// Gets or sets the time between two readings of the sensors in milliseconds.
    /// </summary>
    public int PollInterval { get; set; } = 1000;

    /// <summary>
    /// Gets or sets the time window of the history in the details pane, in minutes.
    /// </summary>
    public int HistoryWindow { get; set; } = 5;
    /// Gets or sets after how many updates drives are asked for their SMART data again; 1 asks at every update.
    /// </summary>
    public int SmartInterval { get; set; } = 1;

    /// <summary>
    /// Gets or sets whether the main window starts minimized.
    /// </summary>
    public bool StartMinimized { get; set; }

    /// <summary>
    /// Gets or sets the identifiers of the sensors pinned to the dashboard, in display order.
    /// </summary>
    public List<string> PinnedSensors { get; set; } = [];

    /// <summary>
    /// Gets or sets the names of the dashboard categories, in display order.
    /// </summary>
    public List<string> DashboardCategories { get; set; } = [];

    /// <summary>
    /// Gets or sets the category of each pinned sensor that has one, by sensor identifier.
    /// </summary>
    public Dictionary<string, string> TileCategories { get; set; } = [];

    /// <summary>
    /// Gets or sets whether an icon in the notification area shows sensor values in its tooltip.
    /// </summary>
    public bool IsTrayIconEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the identifiers of the sensors that the tooltip of the notification area icon shows. Without any,
    /// it shows the pinned sensors.
    /// </summary>
    public List<string> TrayTooltipSensors { get; set; } = [];

    /// <summary>
    /// Gets or sets whether minimizing hides the window to the notification area.
    /// </summary>
    public bool IsMinimizeToTray { get; set; }

    /// <summary>
    /// Gets or sets whether closing the window minimizes it instead of ending the app.
    /// </summary>
    public bool IsMinimizeOnClose { get; set; }

    /// <summary>
    /// Gets or sets whether temperatures are shown in degrees Fahrenheit.
    /// </summary>
    public bool UseFahrenheit { get; set; }

    /// <summary>
    /// Gets or sets whether the gadget with the pinned sensors is shown.
    /// </summary>
    public bool IsGadgetVisible { get; set; }

    /// <summary>
    /// Gets or sets the screen position of the gadget, or null to let the system place it.
    /// </summary>
    public int[] GadgetPosition { get; set; }

    /// <summary>
    /// Gets or sets the screen position of the main window in pixels, or null to center it.
    /// </summary>
    public int[] WindowPosition { get; set; }

    /// <summary>
    /// Gets or sets the size of the main window, or null for the default size.
    /// </summary>
    public double[] WindowSize { get; set; }

    /// <summary>
    /// Gets or sets whether the main window is maximized.
    /// </summary>
    public bool IsWindowMaximized { get; set; }

    /// <summary>
    /// Gets or sets the hidden value columns of the sensor tree: Value, Min, Max or Average.
    /// </summary>
    public List<string> HiddenColumns { get; set; } = [];

    /// <summary>
    /// Gets or sets the widths that the user gave the sensor tree columns, by column: Sensor, Value, Min, Max or Average.
    /// Each is "Auto", a width in pixels such as "120" or a share of the tree width such as "1.5*".
    /// </summary>
    public Dictionary<string, string> ColumnWidths { get; set; } = [];

    /// <summary>
    /// Gets or sets whether the pinned sensors are written to CSV files.
    /// </summary>
    public bool IsLoggingEnabled { get; set; }

    /// <summary>
    /// Gets or sets the least time between two lines of the CSV log in seconds; zero writes every reading.
    /// </summary>
    public int LogInterval { get; set; }

    /// <summary>
    /// Gets or sets whether the CSV log starts a new file every day; otherwise one file per session.
    /// </summary>
    public bool LogFilePerDay { get; set; } = true;

    /// <summary>
    /// Gets or sets the folder for the CSV files, or null for the default folder.
    /// </summary>
    public string LogDirectory { get; set; }

    /// <summary>
    /// Gets or sets whether the web server with data.json runs.
    /// </summary>
    public bool IsWebServerEnabled { get; set; }

    /// <summary>
    /// Gets or sets whether the web server accepts only requests from this computer.
    /// </summary>
    public bool IsWebServerLocalOnly { get; set; } = true;

    /// <summary>
    /// Gets or sets the TCP port of the web server. 8085 is the port of the classic app.
    /// </summary>
    public int WebServerPort { get; set; } = 8085;

    /// <summary>
    /// Gets or sets whether the web server asks for a user name and password.
    /// </summary>
    public bool IsWebServerSignInEnabled { get; set; }

    /// <summary>
    /// Gets or sets the user name for the web server.
    /// </summary>
    public string WebServerUserName { get; set; }

    /// <summary>
    /// Gets or sets the salted hash of the web server password, never the password itself.
    /// </summary>
    public string WebServerPasswordHash { get; set; }

    /// <summary>
    /// Gets or sets the identifiers of the hidden sensors.
    /// </summary>
    public List<string> HiddenSensors { get; set; } = [];

    /// <summary>
    /// Gets or sets the limits above which a sensor raises a warning, by sensor identifier, in the unit of the raw value.
    /// </summary>
    public Dictionary<string, float> SensorLimits { get; set; } = [];

    /// <summary>
    /// Gets or sets the limits below which a sensor raises a warning, by sensor identifier, in the unit of the raw value.
    /// </summary>
    public Dictionary<string, float> SensorLowLimits { get; set; } = [];

    /// <summary>
    /// Gets or sets whether sensors without a limit of their own warn at the limits that their hardware reports.
    /// </summary>
    public bool IsAutomaticLimitEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the kinds of hardware the app leaves alone, by their names, so that new kinds keep their place.
    /// </summary>
    public List<string> DisabledHardware { get; set; } = [];

    /// <summary>
    /// Gets or sets whether the app leaves out drives connected through USB.
    /// </summary>
    public bool ExcludeUsbDrives { get; set; }

    /// <summary>
    /// Gets or sets the identifiers of the sensors that do not warn at the limits of their hardware.
    /// </summary>
    public List<string> AutomaticLimitsOff { get; set; } = [];

    /// <summary>
    /// Gets or sets the reasons each drive was last warned about, by hardware identifier, so a known state does not
    /// warn again.
    /// </summary>
    public Dictionary<string, string> WarnedDrives { get; set; } = [];

    /// <summary>
    /// Gets or sets the nodes of the sensor tree that the user expanded or collapsed, by identifier. Nodes in their
    /// default state are not listed.
    /// </summary>
    public Dictionary<string, bool> ExpandedNodes { get; set; } = [];

    /// <summary>
    /// Gets or sets whether the app looks for a newer version on its own and installs it.
    /// </summary>
    public bool IsAutoUpdateEnabled { get; set; }

    /// <summary>
    /// Gets or sets the time between two looks for a newer version, in hours.
    /// </summary>
    public int UpdateIntervalHours { get; set; } = 24;

    /// <summary>
    /// Gets or sets whether pre-releases count as newer versions.
    /// </summary>
    public bool IncludePreReleases { get; set; }

    /// <summary>
    /// Gets or sets when the app last looked for a newer version, in UTC, or null if never.
    /// </summary>
    public DateTime? LastUpdateCheck { get; set; }

    /// <summary>
    /// Gets the settings file of the app.
    /// </summary>
    public static string DefaultPath { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LibreHardwareMonitor", "LibreHardwareMonitor.Avalonia.json");

    /// <summary>
    /// Loads settings from a file.
    /// </summary>
    /// <param name="path">The settings file.</param>
    /// <returns>The loaded settings, or defaults if the file is missing or invalid.</returns>
    public static ViewSettings Load(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                return JsonSerializer.Deserialize(File.ReadAllText(path), ViewSettingsJsonContext.Default.ViewSettings) ?? new ViewSettings();
            }
        }
        catch (JsonException)
        {
            // Invalid settings fall back to the defaults, which the next change saves over them. A copy keeps the pinned
            // sensors, limits and hidden sensors, for example after going back from a newer version with a new value.
            // An earlier copy stays, since it holds the settings from before the defaults.
            try
            {
                File.Copy(path, Path.ChangeExtension(path, ".invalid.json"), false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Unreadable settings fall back to the defaults.
        }

        return new ViewSettings();
    }

    /// <summary>
    /// Saves the settings to a file, replacing it only after the new content is written completely.
    /// </summary>
    /// <param name="path">The settings file.</param>
    public void Save(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            string temporaryPath = path + ".tmp";
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(this, ViewSettingsJsonContext.Default.ViewSettings));
            File.Move(temporaryPath, path, true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Settings are a convenience, so failing to save must not stop monitoring.
        }
    }
}

/// <summary>
/// Provides trimming-safe JSON serialization for <see cref="ViewSettings" />.
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(ViewSettings))]
internal sealed partial class ViewSettingsJsonContext : JsonSerializerContext;
