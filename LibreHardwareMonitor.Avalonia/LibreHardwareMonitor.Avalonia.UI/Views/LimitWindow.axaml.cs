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
    private readonly TextBlock _message;
    private IDisposable _close;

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
        _message = this.FindControl<TextBlock>("MessageText");
        _message.Text = message;
        WindowStartupLocation = WindowStartupLocation.Manual;

        // The size is known once the window is open and grows with each added warning; the window keeps to the lower
        // right corner of the work area.
        Opened += (_, _) =>
        {
            MoveToCorner();
            _close = DispatcherTimer.RunOnce(Close, TimeSpan.FromSeconds(15));
        };
        SizeChanged += (_, _) => MoveToCorner();
    }

    /// <summary>
    /// Adds a warning to the open window, so warnings in a row stay readable instead of covering each other, and keeps
    /// it open for the full time again.
    /// </summary>
    /// <param name="message">The text of the warning.</param>
    public void Add(string message)
    {
        // The latest warnings only, so the window never grows past the screen.
        string[] lines = (_message.Text + Environment.NewLine + message).Split(Environment.NewLine);
        _message.Text = string.Join(Environment.NewLine, lines.TakeLast(6));
        _close?.Dispose();
        _close = DispatcherTimer.RunOnce(Close, TimeSpan.FromSeconds(15));
    }

    /// <summary>
    /// Moves the window to the lower right corner of the primary work area.
    /// </summary>
    private void MoveToCorner()
    {
        if (Screens.Primary is { } screen)
        {
            PixelSize size = PixelSize.FromSize(ClientSize, screen.Scaling);
            Position = new PixelPoint(screen.WorkingArea.Right - size.Width - 16, screen.WorkingArea.Bottom - size.Height - 16);
        }
    }

    /// <summary>
    /// Closes the warning.
    /// </summary>
    private void OnPointerPressed(object sender, PointerPressedEventArgs e)
    {
        Close();
    }
}
