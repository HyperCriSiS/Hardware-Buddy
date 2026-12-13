// SPDX-License-Identifier: MPL-2.0

using System.Globalization;
using LibreHardwareMonitor.Avalonia.Monitoring.Services;
using LanguageResources = LibreHardwareMonitor.Avalonia.Localization.Resources.Resources;

namespace LibreHardwareMonitor.Avalonia.Mvvm.Services;

/// <summary>
/// Translates the property names and kind values the hardware library reports in English.
/// </summary>
public static class PropertyText
{
    /// <summary>
    /// Gets the translated name of a property, or the name itself if there is no translation, such as for memory timings.
    /// </summary>
    /// <param name="name">The property name from the hardware library.</param>
    /// <returns>The name to show.</returns>
    public static string GetName(string name)
    {
        string key = "Property" + string.Concat(name.Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries)
                                                    .Select(word => char.ToUpperInvariant(word[0]) + word[1..]));
        return LanguageResources.ResourceManager.GetString(key, CultureInfo.CurrentUICulture) ?? name;
    }

    /// <summary>
    /// Gets the translated value of a property whose value is a kind, such as Physical or SSD, or the value itself.
    /// </summary>
    /// <param name="name">The property name from the hardware library.</param>
    /// <param name="value">The property value.</param>
    /// <returns>The value to show.</returns>
    public static string GetValue(string name, string value)
    {
        return name is "Connection" or "Drive type" && value is "Physical" or "Virtual" or "Filter" or "SSD" or "HDD" or "Removable"
            ? SensorGroupName.GetKindName(value)
            : value;
    }
}
