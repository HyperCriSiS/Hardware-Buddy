// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using LibreHardwareMonitor.Avalonia.Mvvm.ViewModels;
using LibreHardwareMonitor.Avalonia.UI.Services;
using LanguageResources = LibreHardwareMonitor.Avalonia.Localization.Resources.Resources;

namespace LibreHardwareMonitor.Avalonia.UI.Views;

/// <summary>
/// The options, by category. Every change applies right away, so the window can stay open beside the sensors.
/// </summary>
public sealed partial class SettingsWindow : Window
{
    /// <summary>
    /// Initializes the window for the designer.
    /// </summary>
    public SettingsWindow()
    {
        AvaloniaXamlLoader.Load(this);

        // Escape closes the window like the other dialogs of the app.
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
                Close();
        };
    }

    /// <summary>
    /// Initializes the window with the options of the view model.
    /// </summary>
    /// <param name="viewModel">The view model of the main window.</param>
    public SettingsWindow(MainWindowViewModel viewModel) : this()
    {
        DataContext = viewModel;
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
    /// Looks for a newer version now and installs it if there is one.
    /// </summary>
    private void OnUpdateClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
            viewModel.Update();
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
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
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

    private void OnSetPasswordClick(object sender, RoutedEventArgs e)
    {
        SetPassword();
    }

    private void OnPasswordKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        SetPassword();
        e.Handled = true;
    }

    /// <summary>
    /// Stores the typed password as a hash and empties the box, so it is never shown again.
    /// </summary>
    private void SetPassword()
    {
        if (DataContext is MainWindowViewModel viewModel && !string.IsNullOrEmpty(PasswordBox.Text))
        {
            viewModel.SetWebServerPassword(PasswordBox.Text);
            PasswordBox.Text = string.Empty;
        }
    }

    /// <summary>
    /// Opens the list of the sensors in the tooltip of the notification area icon.
    /// </summary>
    private void OnTrayTooltipListClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
            new TrayTooltipWindow(viewModel).ShowDialog(this);
    }
}
