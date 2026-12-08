// SPDX-License-Identifier: MPL-2.0

using System.Runtime.Versioning;
using System.Security.Principal;
using System.Xml.Linq;

namespace LibreHardwareMonitor.Avalonia.UI.Services;

/// <summary>
/// Starts the app with Windows through a scheduled task that runs it with administrator rights when the user signs in.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class StartupTask
{
    /// <summary>
    /// The name of the task, the same as the Windows Forms app uses, so that only one of the two starts with Windows.
    /// </summary>
    private const string Name = "LibreHardwareMonitor";

    /// <summary>
    /// Gets or sets whether Windows starts this app. A change that Windows refuses leaves the task as it was.
    /// </summary>
    public static bool IsEnabled
    {
        get
        {
            try
            {
                // The task service throws if there is no task of that name.
                string xml = Connect().GetFolder(@"\").GetTask(Name).Xml;
                return XDocument.Parse(xml).Descendants().Any(element => element.Name.LocalName == "Command" &&
                                                                         string.Equals(element.Value, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception)
            {
                return false;
            }
        }
        set
        {
            try
            {
                if (value)
                {
                    // The numbers are those of the Task Scheduler scripting interface.
                    dynamic service = Connect();
                    dynamic definition = service.NewTask(0);
                    definition.RegistrationInfo.Description = "Starts LibreHardwareMonitor when you sign in to Windows.";
                    definition.Triggers.Create(9).UserId = WindowsIdentity.GetCurrent().Name; // At sign-in of this user.
                    definition.Settings.DisallowStartIfOnBatteries = false;
                    definition.Settings.StopIfGoingOnBatteries = false;
                    definition.Settings.ExecutionTimeLimit = "PT0S";
                    definition.Settings.AllowHardTerminate = false;
                    definition.Principal.RunLevel = 1; // Highest, which needs no prompt.
                    definition.Principal.LogonType = 3; // In the session of the user.
                    dynamic action = definition.Actions.Create(0); // Start a program.
                    action.Path = Environment.ProcessPath;
                    action.WorkingDirectory = Path.GetDirectoryName(Environment.ProcessPath);
                    service.GetFolder(@"\").RegisterTaskDefinition(Name, definition, 6, null, null, 3); // Create or update.
                }
                else if (IsEnabled)
                {
                    // Only a task that starts this app goes; one of the Windows Forms app stays.
                    Connect().GetFolder(@"\").DeleteTask(Name, 0);
                }
            }
            catch (Exception)
            {
                // Windows refused, for example without administrator rights; the getter tells what is in place.
            }
        }
    }

    /// <summary>
    /// Connects to the Task Scheduler of Windows.
    /// </summary>
    private static dynamic Connect()
    {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
        service.Connect();
        return service;
    }
}
