// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace LibreHardwareMonitor.Avalonia.UI.Views;

/// <summary>
/// Asks for a new name or another short text. The dialog result is the text, an empty string for the default, or null
/// when canceled.
/// </summary>
public sealed partial class RenameWindow : Window
{
    private readonly TextBox _nameBox;

    /// <summary>
    /// Initializes the dialog for XAML preview.
    /// </summary>
    public RenameWindow() : this(string.Empty)
    {
    }

    /// <summary>
    /// Initializes the dialog with the current name.
    /// </summary>
    /// <param name="name">The current name.</param>
    /// <param name="title">The window title, or null to ask for a name.</param>
    /// <param name="defaultText">The caption of the button that returns an empty text, or null for the default name.</param>
    /// <param name="message">A line above the text box, such as why the last entry was not taken, or null for none.</param>
    public RenameWindow(string name, string title = null, string defaultText = null, string message = null)
    {
        AvaloniaXamlLoader.Load(this);

        if (message != null)
        {
            TextBlock messageText = this.FindControl<TextBlock>("MessageText");
            messageText.Text = message;
            messageText.IsVisible = true;
        }

        if (title != null)
            Title = title;

        // An empty default text hides the button, for names that have no default.
        if (defaultText != null)
        {
            Button defaultButton = this.FindControl<Button>("DefaultButton");
            defaultButton.Content = defaultText;
            defaultButton.IsVisible = defaultText.Length > 0;
        }

        _nameBox = this.FindControl<TextBox>("NameBox");
        _nameBox.Text = name;
        Opened += (_, _) =>
        {
            _nameBox.Focus();
            _nameBox.SelectAll();
        };
    }

    /// <summary>
    /// Returns the entered name.
    /// </summary>
    private void OnOkClick(object sender, RoutedEventArgs e)
    {
        Close(_nameBox.Text?.Trim() ?? string.Empty);
    }

    /// <summary>
    /// Returns an empty name, which restores the default name.
    /// </summary>
    private void OnDefaultClick(object sender, RoutedEventArgs e)
    {
        Close(string.Empty);
    }

    /// <summary>
    /// Closes without renaming.
    /// </summary>
    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        Close(null);
    }
}
