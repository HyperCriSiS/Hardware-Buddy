// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

namespace LibreHardwareMonitor.Avalonia.UI.Views;

/// <summary>
/// A small window in the corner of the screen that tells that a sensor rose above its limit. It stays on top without
/// taking the focus and closes on a click or after a while.
/// </summary>
public sealed partial class LimitWindow : Window
{
    /// <summary>
    /// Initializes the window for XAML preview.
    /// </summary>
    public LimitWindow() : this(string.Empty)
    {
    }

    /// <summary>
    /// Initializes the window with the warning.
    /// </summary>
    /// <param name="message">The text of the warning.</param>
    public LimitWindow(string message)
    {
        AvaloniaXamlLoader.Load(this);
        this.FindControl<TextBlock>("MessageText").Text = message;
        WindowStartupLocation = WindowStartupLocation.Manual;

        // The size is known once the window is open; then it moves to the lower right corner of the work area.
        Opened += (_, _) =>
        {
            if (Screens.Primary is { } screen)
            {
                PixelSize size = PixelSize.FromSize(ClientSize, screen.Scaling);
                Position = new PixelPoint(screen.WorkingArea.Right - size.Width - 16, screen.WorkingArea.Bottom - size.Height - 16);
            }

            DispatcherTimer.RunOnce(Close, TimeSpan.FromSeconds(15));
        };
    }

    /// <summary>
    /// Closes the warning.
    /// </summary>
    private void OnPointerPressed(object sender, PointerPressedEventArgs e)
    {
        Close();
    }
}
