// SPDX-License-Identifier: MPL-2.0

using System.Diagnostics;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using LanguageResources = LibreHardwareMonitor.Avalonia.Localization.Resources.Resources;

namespace LibreHardwareMonitor.Avalonia.UI.Views;

/// <summary>
/// Shows the name, the version and the license of the app, with links to the project and to the license.
/// </summary>
public sealed partial class AboutWindow : Window
{
    /// <summary>
    /// Initializes the window with the version of the app.
    /// </summary>
    public AboutWindow()
    {
        AvaloniaXamlLoader.Load(this);

        // The build adds the commit after a plus sign, which the window leaves out.
        string version = typeof(AboutWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? string.Empty;
        this.FindControl<TextBlock>("VersionText").Text = string.Format(CultureInfo.CurrentCulture, LanguageResources.AboutVersionFormat, version.Split('+')[0]);
    }

    /// <summary>
    /// Opens the address of the link through Explorer, which runs as the signed-in user, so the browser does not get the
    /// administrator rights of the app.
    /// </summary>
    private void OnLinkClick(object sender, RoutedEventArgs e)
    {
        string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        try
        {
            Process.Start(explorer, (string)((Control)sender).Tag)?.Dispose();
        }
        catch (Win32Exception)
        {
            // Without Explorer the link cannot be opened; the address stays visible as the link text.
        }
    }

    /// <summary>
    /// Closes the window.
    /// </summary>
    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
