// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using LibreHardwareMonitor.Avalonia.Localization.Services;
using LibreHardwareMonitor.Avalonia.UI.Application;
using LibreHardwareMonitor.Avalonia.UI.Services;

namespace LibreHardwareMonitor.Avalonia;

/// <summary>
/// Provides the desktop application entry point.
/// </summary>
internal static class Program
{
    /// <summary>
    /// Starts the application using the language selected from the operating system.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    [STAThread]
    private static void Main(string[] args)
    {
        // A second copy would read the same hardware and overwrite the settings of the first; it shows the first instead.
        if (!SingleInstance.TryClaim())
            return;

        AppCulture.SetCurrent(AppCulture.GetSystemDefaultName());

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
