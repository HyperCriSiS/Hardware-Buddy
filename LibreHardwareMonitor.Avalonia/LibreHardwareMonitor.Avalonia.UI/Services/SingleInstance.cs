// SPDX-License-Identifier: MPL-2.0

using System.Runtime.InteropServices;

namespace LibreHardwareMonitor.Avalonia.UI.Services;

/// <summary>
/// Keeps the app to one running copy per Windows session. A second start shows the running copy instead.
/// </summary>
public static class SingleInstance
{
    private const string Name = @"Local\LibreHardwareMonitor.Avalonia";

    private static Mutex _mutex;
    private static EventWaitHandle _showRequest;

    /// <summary>
    /// Claims the app for this process, or asks the running copy to show its window.
    /// </summary>
    /// <returns>True if this process is the only copy and should start.</returns>
    public static bool TryClaim()
    {
        _mutex = new Mutex(true, Name, out bool created);
        _showRequest = new EventWaitHandle(false, EventResetMode.AutoReset, Name + ".Show");
        if (created)
            return true;

        // Windows lets only the program the user just started bring a window to the front; this passes that on.
        if (OperatingSystem.IsWindows())
            AllowSetForegroundWindow(-1);

        _showRequest.Set();
        return false;
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);

    /// <summary>
    /// Calls an action on a thread pool thread whenever another start asks to show the window.
    /// </summary>
    /// <param name="show">The action that shows the window.</param>
    public static void OnShowRequested(Action show)
    {
        if (_showRequest != null)
            ThreadPool.RegisterWaitForSingleObject(_showRequest, (_, _) => show(), null, Timeout.Infinite, false);
    }
}
