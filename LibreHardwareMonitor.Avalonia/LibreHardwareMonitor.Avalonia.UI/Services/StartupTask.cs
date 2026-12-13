// SPDX-License-Identifier: MPL-2.0

using System.Runtime.Versioning;
using System.Security.Principal;
using System.Xml.Linq;
using LanguageResources = LibreHardwareMonitor.Avalonia.Localization.Resources.Resources;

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
    /// Gets or sets whether Windows starts this app for this user. A change that Windows refuses leaves the task as it was.
    /// </summary>
    public static bool IsEnabled
    {
        get
        {
            try
            {
                // The task service throws if there is no task of that name.
                string xml = Connect().GetFolder(@"\").GetTask(Name).Xml;
                List<XElement> elements = XDocument.Parse(xml).Descendants().ToList();
                WindowsIdentity user = WindowsIdentity.GetCurrent();
                bool Has(string parent, string element, params string[] values) =>
                    elements.Any(e => e.Name.LocalName == element && e.Parent?.Name.LocalName == parent &&
                                      values.Contains(e.Value.Trim('"'), StringComparer.OrdinalIgnoreCase));

                // A task that starts this app when this user signs in, and that nobody switched off.
                return Has("Exec", "Command", Environment.ProcessPath) && Has("LogonTrigger", "UserId", user.User.Value, user.Name) &&
                       !elements.Any(e => e.Name.LocalName == "Enabled" && e.Value == "false");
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
                    definition.RegistrationInfo.Description = LanguageResources.StartupTaskDescription;
                    definition.Triggers.Create(9).UserId = WindowsIdentity.GetCurrent().User.Value; // At sign-in of this user.
                    definition.Settings.DisallowStartIfOnBatteries = false;
                    definition.Settings.StopIfGoingOnBatteries = false;
                    definition.Settings.ExecutionTimeLimit = "PT0S";
                    definition.Settings.AllowHardTerminate = false;
                    definition.Settings.Priority = 4; // Normal, as when started by hand; a task gets below normal otherwise.
                    definition.Principal.RunLevel = 1; // Highest, which needs no prompt.
                    definition.Principal.LogonType = 3; // In the session of the user.
                    dynamic action = definition.Actions.Create(0); // Start a program.
                    action.Path = Environment.ProcessPath;
                    action.WorkingDirectory = Path.GetDirectoryName(Environment.ProcessPath);

                    // Create or update, without the entry that would let a program of the user without administrator rights
                    // start the task, and so the app with them.
                    service.GetFolder(@"\").RegisterTaskDefinition(Name, definition, 6 | 0x10, null, null, 3);
                }
                else if (IsEnabled)
                {
                    // Only a task that starts this app for this user goes; one of the Windows Forms app stays.
                    Connect().GetFolder(@"\").DeleteTask(Name, 0);
                }
            }
            catch (Exception)
            {
                // Windows refused; the getter tells what is in place.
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
