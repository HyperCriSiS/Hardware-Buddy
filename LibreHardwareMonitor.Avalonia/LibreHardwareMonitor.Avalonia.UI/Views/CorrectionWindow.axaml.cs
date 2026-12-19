// SPDX-License-Identifier: MPL-2.0

using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using LibreHardwareMonitor.Avalonia.Monitoring.Models;
using LanguageResources = LibreHardwareMonitor.Avalonia.Localization.Resources.Resources;

namespace LibreHardwareMonitor.Avalonia.UI.Views;

/// <summary>
/// Asks for the numbers that correct the reading of a sensor, such as a temperature offset. The dialog result is one
/// value for each number, or null when canceled.
/// </summary>
public sealed partial class CorrectionWindow : Window
{
    private readonly IReadOnlyList<SensorParameter> _parameters;
    private readonly List<TextBox> _boxes = [];

    /// <summary>
    /// Initializes the dialog for XAML preview.
    /// </summary>
    public CorrectionWindow() : this(string.Empty, [])
    {
    }

    /// <summary>
    /// Initializes the dialog with the numbers in use.
    /// </summary>
    /// <param name="name">The name of the sensor.</param>
    /// <param name="parameters">The numbers of the sensor.</param>
    public CorrectionWindow(string name, IReadOnlyList<SensorParameter> parameters)
    {
        AvaloniaXamlLoader.Load(this);
        _parameters = parameters;
        Title = LanguageResources.CorrectionTitle + ": " + name;

        StackPanel rows = this.FindControl<StackPanel>("Rows");
        foreach (SensorParameter parameter in parameters)
        {
            TextBox box = new() { Text = Format(parameter.Value), Width = 110 };
            AutomationProperties.SetName(box, parameter.Name);
            _boxes.Add(box);

            TextBlock label = new() { Text = parameter.Name, VerticalAlignment = VerticalAlignment.Center };
            TextBlock standard = new()
            {
                Text = LanguageResources.SortDefault + ": " + Format(parameter.DefaultValue),
                Margin = new(0, 0, 12, 0),
                Opacity = 0.7,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(standard, 1);
            Grid.SetColumn(box, 2);

            Grid row = new() { ColumnDefinitions = new("*,Auto,Auto"), Background = global::Avalonia.Media.Brushes.Transparent };
            row.Children.AddRange([label, standard, box]);
            ToolTip.SetTip(row, parameter.Description);
            rows.Children.Add(row);
        }

        Opened += (_, _) =>
        {
            _boxes.FirstOrDefault()?.Focus();
            _boxes.FirstOrDefault()?.SelectAll();
        };
    }

    /// <summary>
    /// Formats a number for its box.
    /// </summary>
    private static string Format(float value)
    {
        return value.ToString(CultureInfo.CurrentCulture);
    }

    /// <summary>
    /// Returns the numbers, or asks again if one is invalid. The reference resistance Rf and the impulse rate of a flow
    /// meter divide, so they cannot be 0.
    /// </summary>
    private void OnOkClick(object sender, RoutedEventArgs e)
    {
        List<float> values = [];
        for (int i = 0; i < _boxes.Count; i++)
        {
            if (!float.TryParse(_boxes[i].Text, NumberStyles.Float, CultureInfo.CurrentCulture, out float value) ||
                !float.IsFinite(value) ||
                value == 0 && _parameters[i].Name is "Rf [kΩ]" or "Impulse Rate")
            {
                this.FindControl<TextBlock>("MessageText").IsVisible = true;
                _boxes[i].Focus();
                _boxes[i].SelectAll();
                return;
            }

            values.Add(value);
        }

        // Unchanged numbers change nothing, so the minimum, maximum and average of the sensor stay.
        Close(values.SequenceEqual(_parameters.Select(parameter => parameter.Value)) ? null : values);
    }

    /// <summary>
    /// Fills in the default numbers.
    /// </summary>
    private void OnDefaultClick(object sender, RoutedEventArgs e)
    {
        for (int i = 0; i < _boxes.Count; i++)
            _boxes[i].Text = Format(_parameters[i].DefaultValue);
    }

    /// <summary>
    /// Closes without a change.
    /// </summary>
    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        Close(null);
    }
}
