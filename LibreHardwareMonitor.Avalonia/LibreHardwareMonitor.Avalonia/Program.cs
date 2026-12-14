// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using LibreHardwareMonitor.Avalonia.Localization.Services;
using LibreHardwareMonitor.Avalonia.Mvvm.Services;
using LibreHardwareMonitor.Avalonia.UI.Application;
using LibreHardwareMonitor.Avalonia.UI.Services;

namespace LibreHardwareMonitor.Avalonia;

/// <summary>
/// Provides the desktop application entry point.
/// </summary>
internal static class Program
{
    /// <summary>
    /// Starts the application in the language chosen in the options, or else the one of the operating system.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    [STAThread]
    private static void Main(string[] args)
    {
        // A downloaded version started to replace the installed one copies itself over it and starts it.
        if (OperatingSystem.IsWindows() && AppUpdater.TryApply(args))
            return;

        // A second copy would read the same hardware and overwrite the settings of the first; it shows the first instead.
        if (!SingleInstance.TryClaim())
            return;

        // The texts are read once when the windows are built, so a new language applies from the next start.
        string language = ViewSettings.Load(ViewSettings.DefaultPath).Language;
        AppCulture.SetCurrent(AppCulture.IsSupported(language) ? language : AppCulture.GetSystemDefaultName());

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>
    /// Configures the desktop renderer and application services.
    /// </summary>
    /// <returns>The configured Avalonia application builder.</returns>
    private static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
    }
}
