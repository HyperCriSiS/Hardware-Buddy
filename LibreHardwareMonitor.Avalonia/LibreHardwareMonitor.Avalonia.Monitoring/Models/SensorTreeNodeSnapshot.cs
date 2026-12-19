// SPDX-License-Identifier: MPL-2.0

using LibreHardwareMonitor.Hardware;

namespace LibreHardwareMonitor.Avalonia.Monitoring.Models;

/// <summary>
/// Describes one computer, hardware, category or sensor tree node.
/// </summary>
public sealed class SensorTreeNodeSnapshot
{
    /// <summary>
    /// Initializes a sensor tree node snapshot.
    /// </summary>
    /// <param name="identifier">The stable tree node identifier.</param>
    /// <param name="name">The display name supplied by the device or category.</param>
    /// <param name="kind">The role of the node in the tree.</param>
    /// <param name="hardwareType">The hardware type for hardware nodes.</param>
    /// <param name="sensorType">The measurement type for category and sensor nodes.</param>
    /// <param name="value">The latest sensor value, when available.</param>
    /// <param name="min">The minimum sensor value, when available.</param>
    /// <param name="max">The maximum sensor value, when available.</param>
    /// <param name="children">The child nodes.</param>
    /// <param name="properties">The static hardware properties, if applicable.</param>
    /// <param name="average">The average sensor value since monitoring started, if applicable.</param>
    /// <param name="isAdvanced">Whether the sensor is hidden by default and shown only with Show hidden.</param>
    /// <param name="lowLimit">The value the sensor should stay above, as its hardware reports it or its standard specifies it, if any.</param>
    /// <param name="highLimit">The value the sensor should stay below, as its hardware reports it or its standard specifies it, if any.</param>
    /// <param name="criticalLowLimit">The critical value the sensor must stay above, as its hardware reports it, if any.</param>
    /// <param name="criticalHighLimit">The critical value the sensor must stay below, as its hardware reports it, if any.</param>
    /// <param name="isTemperatureDifference">Whether the temperature is a difference, such as the distance to TjMax, which converts to Fahrenheit without the offset.</param>
    public SensorTreeNodeSnapshot(string identifier,
        string name,
        SensorTreeNodeKind kind,
        HardwareType? hardwareType,
        SensorType? sensorType,
        float? value,
        float? min,
        float? max,
        IReadOnlyList<SensorTreeNodeSnapshot> children,
        IReadOnlyDictionary<string, string> properties = null,
        float? average = null,
        bool isAdvanced = false,
        float? lowLimit = null,
        float? highLimit = null,
        float? criticalLowLimit = null,
        float? criticalHighLimit = null,
        bool isTemperatureDifference = false,
        string defaultName = null)
    {
        Identifier = identifier;
        Name = name;
        Kind = kind;
        HardwareType = hardwareType;
        SensorType = sensorType;
        Value = value;
        Min = min;
        Max = max;
        Children = children;
        Properties = properties;
        Average = average;
        IsAdvanced = isAdvanced;
        LowLimit = lowLimit;
        HighLimit = highLimit;
        CriticalLowLimit = criticalLowLimit;
        CriticalHighLimit = criticalHighLimit;
        IsTemperatureDifference = isTemperatureDifference;
        DefaultName = defaultName ?? name;
    }

    /// <summary>
    /// Gets whether the temperature is a difference, such as the distance to TjMax, which converts to Fahrenheit
    /// without the offset.
    /// </summary>
    public bool IsTemperatureDifference { get; }

    /// <summary>
    /// Gets the name the hardware library gives the node, which a rename or a board file does not change.
    /// </summary>
    public string DefaultName { get; }

    /// <summary>
    /// Gets the stable tree node identifier.
    /// </summary>
    public string Identifier { get; }

    /// <summary>
    /// Gets the display name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the tree node kind.
    /// </summary>
    public SensorTreeNodeKind Kind { get; }

    /// <summary>
    /// Gets the hardware type for a hardware node.
    /// </summary>
    public HardwareType? HardwareType { get; }

    /// <summary>
    /// Gets the measurement type for a category or sensor.
    /// </summary>
    public SensorType? SensorType { get; }

    /// <summary>
    /// Gets the latest sensor value.
    /// </summary>
    public float? Value { get; }

    /// <summary>
    /// Gets the minimum recorded sensor value.
    /// </summary>
    public float? Min { get; }

    /// <summary>
    /// Gets the maximum recorded sensor value.
    /// </summary>
    public float? Max { get; }

    /// <summary>
    /// Gets the average sensor value since monitoring started.
    /// </summary>
    public float? Average { get; }

    /// <summary>
    /// Gets whether the sensor is hidden by default and shown only with Show hidden.
    /// </summary>
    public bool IsAdvanced { get; }

    /// <summary>
    /// Gets the value the sensor should stay above, as its hardware reports it or its standard specifies it, or null.
    /// </summary>
    public float? LowLimit { get; }

    /// <summary>
    /// Gets the value the sensor should stay below, as its hardware reports it or its standard specifies it, or null.
    /// </summary>
    public float? HighLimit { get; }

    /// <summary>
    /// Gets the critical value the sensor must stay above, as its hardware reports it, or null.
    /// </summary>
    public float? CriticalLowLimit { get; }

    /// <summary>
    /// Gets the critical value the sensor must stay below, as its hardware reports it, or null.
    /// </summary>
    public float? CriticalHighLimit { get; }

    /// <summary>
    /// Gets the child nodes.
    /// </summary>
    public IReadOnlyList<SensorTreeNodeSnapshot> Children { get; }

    /// <summary>
    /// Gets the numbers that correct the reading of a sensor, or null if it has none.
    /// </summary>
    public IReadOnlyList<SensorParameter> Parameters { get; init; }

    /// <summary>
    /// Gets the control of the fan or pump behind a duty cycle, or null if the sensor only reads it.
    /// </summary>
    public SensorControl Control { get; init; }

    /// <summary>
    /// Gets the static hardware properties, or null for other nodes.
    /// </summary>
    public IReadOnlyDictionary<string, string> Properties { get; }
}
