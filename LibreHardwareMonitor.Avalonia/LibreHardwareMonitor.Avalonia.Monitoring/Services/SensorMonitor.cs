// SPDX-License-Identifier: MPL-2.0

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using LibreHardwareMonitor.Avalonia.Monitoring.Models;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Hardware.Storage;

namespace LibreHardwareMonitor.Avalonia.Monitoring.Services;

/// <summary>
/// Reads enabled hardware and publishes sensor tree snapshots.
/// </summary>
public sealed class SensorMonitor : IDisposable
{
    /// <summary>
    /// Cancels the background polling loop during shutdown.
    /// </summary>
    private readonly CancellationTokenSource _cancellation = new();

    /// <summary>
    /// Owns the hardware devices queried by this monitor.
    /// </summary>
    private readonly Computer _computer;

    /// <summary>
    /// Stores custom names, or null if they are not kept between sessions.
    /// </summary>
    private readonly JsonSettings _settings;

    /// <summary>
    /// Holds renames requested by the user until the polling thread applies them.
    /// </summary>
    private readonly ConcurrentQueue<(string Identifier, string Name)> _renames = new();

    /// <summary>
    /// Holds corrections requested by the user until the polling thread applies them.
    /// </summary>
    private readonly ConcurrentQueue<(string Identifier, IReadOnlyList<float> Values)> _corrections = new();

    /// <summary>
    /// Holds duty cycles requested by the user until the polling thread applies them.
    /// </summary>
    private readonly ConcurrentQueue<(string Identifier, float? Value)> _dutyCycles = new();

    /// <summary>
    /// The folder with the board files, or null to use none.
    /// </summary>
    private readonly string _boardDirectory;

    /// <summary>
    /// The sensors whose stored name was already checked for an old placeholder.
    /// </summary>
    private readonly HashSet<string> _namesChecked = [];

    /// <summary>
    /// Sensor names and hidden flags for this motherboard from the board files.
    /// </summary>
    private IReadOnlyDictionary<string, (string Name, bool Hidden)> _boardDefinitions = new Dictionary<string, (string Name, bool Hidden)>();

    /// <summary>
    /// Report requests, answered on the polling thread because the hardware library is not thread safe.
    /// </summary>
    private readonly ConcurrentQueue<TaskCompletionSource<string>> _reportRequests = new();

    /// <summary>
    /// 1 while a reset of the minimum, maximum and average values waits for the polling thread.
    /// </summary>
    private int _resetValuesRequested;

    /// <summary>
    /// 1 while a request to open all hardware again waits for the polling thread.
    /// </summary>
    private int _resetHardwareRequested;

    /// <summary>
    /// The hardware groups to leave alone and whether to leave out USB drives, as last requested, for the polling thread.
    /// </summary>
    private volatile HardwareRequest _hardwareRequest;

    private sealed record HardwareRequest(HashSet<HardwareGroup> Disabled, bool ExcludeUsbDrives);

    /// <summary>
    /// Completes once the polling thread closed the hardware, and is null while the hardware may be open.
    /// </summary>
    private volatile TaskCompletionSource _closeRequest;

    /// <summary>
    /// A pause between two polls longer than this is treated as a resume from sleep.
    /// </summary>
    private static readonly TimeSpan ResumeGap = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Initializes the monitor.
    /// </summary>
    /// <param name="settings">Stores custom names between sessions, or null to keep them only in memory.</param>
    public SensorMonitor(JsonSettings settings = null, string boardDirectory = null)
    {
        _boardDirectory = boardDirectory;
        _settings = settings;
        _computer = settings == null ? new Computer() : new Computer(settings);
        _computer.IsBatteryEnabled = true;
        _computer.IsControllerEnabled = true;
        _computer.IsCpuEnabled = true;
        _computer.IsGpuEnabled = true;
        _computer.IsMemoryEnabled = true;
        _computer.IsMotherboardEnabled = true;
        _computer.IsNetworkEnabled = true;
        _computer.IsPowerMonitorEnabled = true;
        _computer.IsPsuEnabled = true;
        _computer.IsStorageEnabled = true;
    }

    /// <summary>
    /// Keeps properties, because reading them can access the device.
    /// </summary>
    private readonly ConditionalWeakTable<IHardware, CachedProperties> _properties = new();

    /// <summary>
    /// How long properties are kept before they are read again, because some of them change slowly, for example SMART values.
    /// </summary>
    private static readonly TimeSpan PropertiesLifetime = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Keeps the running minimum, maximum and average of the sensors.
    /// </summary>
    private readonly ConditionalWeakTable<ISensor, RunningStatistics> _statistics = new();

    /// <summary>
    /// The devices whose last update failed, by identifier. Their sensors show no value.
    /// </summary>
    private readonly HashSet<string> _failedHardware = new();

    /// <summary>
    /// Whether the minimum, maximum and average were reset. The minimum and maximum then come from the readings of the
    /// monitor instead of the hardware library, which keeps them since the hardware was opened.
    /// </summary>
    private bool _valuesReset;

    private volatile int _pollInterval = 1000;

    /// <summary>
    /// Gets or sets the time between two readings in milliseconds, from 250 to 10000. A change applies from the next reading.
    /// </summary>
    public int PollInterval
    {
        get { return _pollInterval; }
        set { _pollInterval = Math.Clamp(value, 250, 10000); }
    }

    /// <summary>
    /// Tracks the running polling task so monitoring starts only once.
    /// </summary>
    private Task _worker;

    /// <summary>
    /// Occurs when a fresh hardware tree is available.
    /// </summary>
    public event Action<SensorTreeSnapshot> SnapshotAvailable;

    /// <summary>
    /// Occurs when hardware polling fails.
    /// </summary>
    public event Action<string> ErrorOccurred;

    /// <summary>
    /// Starts hardware polling on a background task.
    /// </summary>
    public void Start()
    {
        if (_worker != null)
        {
            return;
        }

        _worker = Task.Run(() => RunAsync(_cancellation.Token));
    }

    /// <summary>
    /// Renames a sensor or hardware device. The name is applied on the polling thread and stored in the settings.
    /// </summary>
    /// <param name="identifier">The identifier of the sensor or hardware.</param>
    /// <param name="name">The new name, or empty to restore the default name.</param>
    public void Rename(string identifier, string name)
    {
        _renames.Enqueue((identifier, name?.Trim() ?? string.Empty));
    }

    /// <summary>
    /// Sets the parameters that correct the reading of a sensor. They are applied on the polling thread and stored in the
    /// settings.
    /// </summary>
    /// <param name="identifier">The identifier of the sensor.</param>
    /// <param name="values">The values in the order of the parameters. A default value is not stored.</param>
    public void Correct(string identifier, IReadOnlyList<float> values)
    {
        _corrections.Enqueue((identifier, values));
    }

    /// <summary>
    /// Fixes the duty cycle of a fan or pump, or hands it back to the hardware. It is applied on the polling thread and
    /// stored in the settings. Closing the hardware hands every duty cycle back, opening it fixes the stored ones again.
    /// </summary>
    /// <param name="identifier">The identifier of the duty cycle sensor.</param>
    /// <param name="value">The duty cycle in percent, or null for the control by the hardware.</param>
    public void SetDutyCycle(string identifier, float? value)
    {
        _dutyCycles.Enqueue((identifier, value));
    }

    /// <summary>
    /// Resets the minimum, maximum and average of every sensor with the next reading.
    /// </summary>
    public void ResetValues()
    {
        Interlocked.Exchange(ref _resetValuesRequested, 1);
    }

    /// <summary>
    /// Closes and opens all hardware again with the next reading, for example after a device was connected.
    /// </summary>
    public void ResetHardware()
    {
        Interlocked.Exchange(ref _resetHardwareRequested, 1);
    }

    /// <summary>
    /// Chooses the hardware to read. The change applies with the next reading.
    /// </summary>
    /// <param name="disabled">The groups to leave alone.</param>
    /// <param name="excludeUsbDrives">Whether to leave out drives connected through USB.</param>
    public void SetHardware(IEnumerable<HardwareGroup> disabled, bool excludeUsbDrives)
    {
        _hardwareRequest = new HardwareRequest([.. disabled], excludeUsbDrives);
    }

    /// <summary>
    /// Applies the last hardware choice on the polling thread, which owns the hardware.
    /// </summary>
    private void ApplyHardware()
    {
        HardwareRequest request = _hardwareRequest;
        if (request == null)
            return;

        bool Enabled(HardwareGroup group) => !request.Disabled.Contains(group);
        _computer.IsMotherboardEnabled = Enabled(HardwareGroup.Motherboard);
        _computer.IsMemoryEnabled = Enabled(HardwareGroup.Memory);

        // The integrated Intel GPU is read through the CPU, so the graphics cards open again when the CPU choice changes.
        if (_computer.IsCpuEnabled != Enabled(HardwareGroup.Cpu))
        {
            _computer.IsGpuEnabled = false;
            _computer.IsCpuEnabled = Enabled(HardwareGroup.Cpu);
        }

        _computer.IsGpuEnabled = Enabled(HardwareGroup.Gpu);
        _computer.IsNetworkEnabled = Enabled(HardwareGroup.Network);
        _computer.IsControllerEnabled = Enabled(HardwareGroup.Controller);
        _computer.IsPsuEnabled = Enabled(HardwareGroup.Psu);
        _computer.IsBatteryEnabled = Enabled(HardwareGroup.Battery);
        _computer.IsPowerMonitorEnabled = Enabled(HardwareGroup.PowerMonitor);

        // The drives are listed when the storage group opens, so a change of the USB choice opens it again.
        bool usbChanged = StorageDevice.ExcludeUsbDevices != request.ExcludeUsbDrives;
        StorageDevice.ExcludeUsbDevices = request.ExcludeUsbDrives;
        if (usbChanged && _computer.IsStorageEnabled)
            _computer.IsStorageEnabled = false;
        _computer.IsStorageEnabled = Enabled(HardwareGroup.Storage);

        // The choice is done only now, so that after a switch that failed the whole choice is applied again with the next
        // attempt. A newer choice made meanwhile stays.
        Interlocked.CompareExchange(ref _hardwareRequest, null, request);
    }

    /// <summary>
    /// Closes all hardware and pauses the readings until <see cref="OpenHardware"/>, for example so that a driver can be
    /// replaced while no device holds it open.
    /// </summary>
    /// <returns>A task that completes once the hardware is closed.</returns>
    public Task CloseHardwareAsync()
    {
        TaskCompletionSource request = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _closeRequest = request;
        return request.Task;
    }

    /// <summary>
    /// Opens the hardware again after <see cref="CloseHardwareAsync"/>.
    /// </summary>
    public void OpenHardware()
    {
        _closeRequest = null;
    }

    /// <summary>
    /// Creates the hardware report of the library without personal details such as serial numbers.
    /// </summary>
    /// <returns>The anonymized report.</returns>
    public Task<string> CreateReportAsync()
    {
        TaskCompletionSource<string> request = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _reportRequests.Enqueue(request);
        return request.Task;
    }

    /// <summary>
    /// Answers the requested reports.
    /// </summary>
    private void CreateReports()
    {
        while (_reportRequests.TryDequeue(out TaskCompletionSource<string> request))
        {
            try
            {
                request.SetResult(ReportAnonymizer.Anonymize(_computer.GetReport(), Environment.MachineName, Environment.UserName));
            }
            catch (Exception exception)
            {
                request.SetException(exception);
            }
        }
    }

    /// <summary>
    /// The settings key suffix that marks a name chosen by the user.
    /// </summary>
    private const string UserNameKey = "userName";

    /// <summary>
    /// Loads the board files for the motherboard of this computer.
    /// </summary>
    private void LoadBoardDefinitions()
    {
        _boardDefinitions = _boardDirectory == null
            ? new Dictionary<string, (string Name, bool Hidden)>()
            : BoardDefinitions.Load(_boardDirectory, _computer.SMBios?.Board?.ProductName);
    }

    /// <summary>
    /// Gets whether the user renamed a sensor. Names stored before this was tracked count as the user's choice.
    /// </summary>
    private bool IsRenamedByUser(string identifier)
    {
        if (_settings == null)
            return false;

        string marker = _settings.GetValue(identifier + "/" + UserNameKey, null);
        return marker == "1" || marker == null && _settings.Contains(identifier + "/name");
    }

    /// <summary>
    /// Forgets stored names that are only an old default, such as "Fan #1" stored before the board got its fan names.
    /// Older versions stored the default name when a rename was reverted, so such a placeholder without the marker of a
    /// user rename gives way to the current default. Sensors show up once they have a value, so this runs with every poll
    /// and checks each sensor once.
    /// </summary>
    private void ForgetPlaceholderNames(IHardware hardware)
    {
        if (_settings == null)
            return;

        foreach (ISensor sensor in hardware.Sensors)
        {
            string identifier = sensor.Identifier.ToString();

            // Only the generic name this sensor itself would have, so a user who renumbered sensors keeps the names.
            string placeholder = sensor.SensorType switch
            {
                SensorType.Temperature => "Temperature",
                SensorType.Fan or SensorType.Control => "Fan",
                SensorType.Voltage => "Voltage",
                _ => null
            };

            if (_namesChecked.Add(identifier) &&
                placeholder != null &&
                sensor.Name == placeholder + " #" + (sensor.Index + 1) &&
                _settings.GetValue(identifier + "/" + UserNameKey, null) == null &&
                _settings.Contains(identifier + "/name"))
            {
                sensor.Name = string.Empty;
            }
        }

        foreach (IHardware subHardware in hardware.SubHardware)
            ForgetPlaceholderNames(subHardware);
    }

    /// <summary>
    /// Gets the name and hidden flag of a sensor, using the board files unless the user renamed it.
    /// </summary>
    private (string Name, bool Hidden) GetDisplayName(ISensor sensor)
    {
        string identifier = sensor.Identifier.ToString();

        if (!_boardDefinitions.TryGetValue(identifier, out (string Name, bool Hidden) definition))
            return (sensor.Name, sensor.IsDefaultHidden);

        string name = definition.Name != null && !IsRenamedByUser(identifier) ? definition.Name : sensor.Name;
        return (name, sensor.IsDefaultHidden || definition.Hidden);
    }

    /// <summary>
    /// Applies the requested renames.
    /// </summary>
    private void ApplyRenames()
    {
        while (_renames.TryDequeue(out (string Identifier, string Name) rename))
        {
            // Confirming the name from a board file unchanged in the rename dialog is not a choice of the user, so it
            // keeps following the board file.
            if (_boardDefinitions.TryGetValue(rename.Identifier, out (string Name, bool Hidden) definition) && rename.Name == definition.Name)
                rename = (rename.Identifier, string.Empty);

            foreach (IHardware hardware in _computer.Hardware)
            {
                Rename(hardware, rename.Identifier, rename.Name);
            }

            // Remember whether the user chose the name, so names from board files never replace it.
            _settings?.SetValue(rename.Identifier + "/" + UserNameKey, rename.Name.Length > 0 ? "1" : "0");
        }
    }

    /// <summary>
    /// Applies the requested corrections.
    /// </summary>
    private void ApplyCorrections()
    {
        while (_corrections.TryDequeue(out (string Identifier, IReadOnlyList<float> Values) correction))
        {
            foreach (ISensor sensor in _computer.Hardware.SelectMany(GetSensors).Where(sensor => sensor.Identifier.ToString() == correction.Identifier))
            {
                for (int i = 0; i < Math.Min(sensor.Parameters.Count, correction.Values.Count); i++)
                {
                    if (correction.Values[i] == sensor.Parameters[i].DefaultValue)
                        sensor.Parameters[i].IsDefault = true;
                    else
                        sensor.Parameters[i].Value = correction.Values[i];
                }

                // The readings so far were taken with the old correction.
                sensor.ResetMin();
                sensor.ResetMax();
                _statistics.Remove(sensor);
            }
        }
    }

    /// <summary>
    /// Applies the requested duty cycles.
    /// </summary>
    private void ApplyDutyCycles()
    {
        while (_dutyCycles.TryDequeue(out (string Identifier, float? Value) request))
        {
            foreach (ISensor sensor in _computer.Hardware.SelectMany(GetSensors).Where(sensor => sensor.Identifier.ToString() == request.Identifier))
            {
                if (GetControl(sensor) is not { } control)
                    continue;

                // A device that fails here must not close all others, and at exit every fan still has to be handed back.
                try
                {
                    if (request.Value is { } value)
                        control.SetSoftware(Math.Clamp(value, control.MinSoftwareValue, control.MaxSoftwareValue));
                    else
                        control.SetDefault();
                }
                catch (Exception exception) when (exception is not OutOfMemoryException)
                {
                    ErrorOccurred?.Invoke(exception.Message);
                }
            }
        }
    }

    /// <summary>
    /// Gets the control of a duty cycle on a motherboard or graphics card. The library does not hand the fans of USB
    /// coolers, fan controllers and power monitors back to the device reliably, so their duty cycle is only shown.
    /// </summary>
    private static IControl GetControl(ISensor sensor)
    {
        return sensor.SensorType == SensorType.Control &&
               sensor.Hardware.HardwareType is HardwareType.SuperIO or HardwareType.GpuNvidia or HardwareType.GpuAmd
            ? sensor.Control
            : null;
    }

    /// <summary>
    /// Gets the sensors of a device and its child devices.
    /// </summary>
    private static IEnumerable<ISensor> GetSensors(IHardware hardware)
    {
        return hardware.Sensors.Concat(hardware.SubHardware.SelectMany(GetSensors));
    }

    /// <summary>
    /// Renames the hardware, one of its sensors or one of its child devices with the given identifier.
    /// </summary>
    private static void Rename(IHardware hardware, string identifier, string name)
    {
        if (hardware.Identifier.ToString() == identifier)
        {
            hardware.Name = name;
        }

        foreach (ISensor sensor in hardware.Sensors)
        {
            if (sensor.Identifier.ToString() == identifier)
            {
                sensor.Name = name;
            }
        }

        foreach (IHardware subHardware in hardware.SubHardware)
        {
            Rename(subHardware, identifier, name);
        }
    }

    /// <summary>
    /// Requests cancellation of the polling loop.
    /// </summary>
    public void Dispose()
    {
        _cancellation.Cancel();

        // The polling thread applies the last renames, closes the hardware and saves the names. Waiting keeps the
        // process from ending in the middle of a bus access or before the fans are handed back, without letting a hanging
        // device block the exit for good.
        try
        {
            _worker?.Wait(TimeSpan.FromSeconds(10));
        }
        catch (AggregateException)
        {
        }
    }

    /// <summary>
    /// Opens the hardware library and publishes snapshots until cancelled.
    /// </summary>
    /// <param name="cancellationToken">The token controlling the polling loop.</param>
    /// <returns>A task that completes when polling stops.</returns>
    private async Task RunAsync(CancellationToken cancellationToken)
    {
        long lastPoll = Environment.TickCount64;
        long nextPoll = lastPoll;
        bool closed = true;
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    if (_closeRequest is { } closeRequest)
                    {
                        _computer.Close();
                        closed = true;
                        closeRequest.TrySetResult();
                        await Task.Delay(250, cancellationToken);
                        continue;
                    }

                    if (closed)
                    {
                        ApplyHardware();
                        _computer.Open();
                        LoadBoardDefinitions();
                        closed = false;

                        // A request to open the hardware again while it was opened is already fulfilled.
                        Interlocked.Exchange(ref _resetHardwareRequested, 0);
                        lastPoll = nextPoll = Environment.TickCount64;
                    }

                    ApplyHardware();

                    // The tick count keeps running during sleep, so a long gap means the system was asleep. Some chips
                    // lose their configuration then and report 0 RPM or full duty until they are opened again. The user
                    // can ask for the same, for example after connecting a device.
                    bool resetRequested = Interlocked.Exchange(ref _resetHardwareRequested, 0) == 1;
                    long now = Environment.TickCount64;
                    if (resetRequested || now - lastPoll > ResumeGap.TotalMilliseconds)
                    {
                        _computer.Reset();
                        LoadBoardDefinitions();

                        // A request during the reset is fulfilled by it, and the time the reset took is no gap, so that a
                        // slow reset does not cause the next one.
                        Interlocked.Exchange(ref _resetHardwareRequested, 0);
                    }

                    long pollStart = Environment.TickCount64;

                    // Each sensor starts over when it is read next, also one that is inactive at the moment.
                    if (Interlocked.Exchange(ref _resetValuesRequested, 0) == 1)
                    {
                        _statistics.Clear();
                        _valuesReset = true;
                    }

                    ApplyCorrections();
                    ApplyDutyCycles();
                    foreach (IHardware hardware in _computer.Hardware)
                    {
                        UpdateHardware(hardware);
                        ForgetPlaceholderNames(hardware);
                    }

                    ApplyRenames();
                    CreateReports();
                    SnapshotAvailable?.Invoke(CreateSnapshot());
                    _settings?.SaveIfChanged();

                    // A reading starts every interval on a fixed schedule, so neither the update time nor the delay adds up.
                    // After a poll that overran it, such as the reset after sleep, the schedule starts over a full interval
                    // later, so rates are not computed over a few milliseconds.
                    int interval = _pollInterval;
                    nextPoll += interval;
                    long current = Environment.TickCount64;
                    if (nextPoll - current < interval / 10)
                        nextPoll = current + interval;

                    // The gap is measured over the wait, so a slow poll or report is not taken for sleep. Sleep that falls
                    // into a poll makes that poll far longer than any report takes, and asks for the reset as well.
                    if (current - pollStart > ResumeGap.TotalMilliseconds)
                        Interlocked.Exchange(ref _resetHardwareRequested, 1);

                    lastPoll = current;
                    await Task.Delay(TimeSpan.FromMilliseconds(nextPoll - current), cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                {
                    // A failure outside a single device, such as opening a group or the reset after sleep, must not end
                    // the readings for good. The hardware is opened again after a pause, which also retries the failure.
                    ErrorOccurred?.Invoke(exception.Message);
                    CloseQuietly();
                    closed = true;

                    // A report cannot be created without the hardware; the report window says why.
                    while (_reportRequests.TryDequeue(out TaskCompletionSource<string> request))
                        request.TrySetException(exception);
                    await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        finally
        {
            // Closed hardware has no sensors to take a name; the rename would only mark the default name as chosen.
            try
            {
                if (!closed)
                {
                    ApplyCorrections();
                    ApplyDutyCycles();
                    ApplyRenames();
                }
            }
            finally
            {
                // Always, because closing hands the fans back to the hardware.
                CloseQuietly();
            }

            _settings?.SaveIfChanged();

            // A report asked for during the exit gets no answer anymore.
            while (_reportRequests.TryDequeue(out TaskCompletionSource<string> request))
                request.TrySetCanceled();
        }
    }

    /// <summary>
    /// Closes the hardware, ignoring a device that fails while closing.
    /// </summary>
    private void CloseQuietly()
    {
        try
        {
            _computer.Close();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
        }
    }

    /// <summary>
    /// Refreshes a hardware device and all its child devices.
    /// </summary>
    /// <param name="hardware">The hardware device to refresh.</param>
    private void UpdateHardware(IHardware hardware)
    {
        // A device that fails, such as a USB power supply unplugged or not answering after sleep, keeps its last
        // values; it must not end the readings and limit warnings of all others. Its sensors show no value until it
        // works again, so neither the tree nor a limit warning relies on a stale reading.
        try
        {
            hardware.Update();
            _failedHardware.Remove(hardware.Identifier.ToString());
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _failedHardware.Add(hardware.Identifier.ToString());
        }

        foreach (IHardware subHardware in hardware.SubHardware)
        {
            UpdateHardware(subHardware);
        }
    }

    /// <summary>
    /// Tells whether a temperature sensor reports a difference rather than a temperature, by the name the hardware
    /// library gives it, which renames do not change.
    /// </summary>
    /// <param name="sensor">The sensor.</param>
    /// <returns>True for a temperature difference.</returns>
    private static bool IsTemperatureDifference(ISensor sensor)
    {
        return sensor.SensorType == SensorType.Temperature &&
               (sensor.DefaultName.EndsWith("Distance to TjMax", StringComparison.Ordinal) ||
                sensor.DefaultName.Equals("Temperature Sensor Resolution", StringComparison.Ordinal));
    }

    /// <summary>
    /// Gets the critical low limit a device reports, if it is plausible enough to warn with.
    /// </summary>
    /// <param name="limits">The critical limits, or null.</param>
    /// <returns>The limit, or null.</returns>
    private static float? PlausibleLow(ICriticalSensorLimits limits)
    {
        return IsPlausible(limits) && limits.CriticalLowLimit > 0 ? limits.CriticalLowLimit : null;
    }

    /// <summary>
    /// Gets the critical high limit a device reports, if it is plausible enough to warn with.
    /// </summary>
    /// <param name="limits">The critical limits, or null.</param>
    /// <returns>The limit, or null.</returns>
    private static float? PlausibleHigh(ICriticalSensorLimits limits)
    {
        return IsPlausible(limits) && limits.CriticalHighLimit > 0 ? limits.CriticalHighLimit : null;
    }

    /// <summary>
    /// Tells whether critical limits make sense together. Some devices, such as Corsair power supplies, report 0 or the
    /// same value for both, which would put the sensor outside its limits from the start.
    /// </summary>
    /// <param name="limits">The critical limits, or null.</param>
    /// <returns>True if the limits may be used.</returns>
    private static bool IsPlausible(ICriticalSensorLimits limits)
    {
        return limits != null && !(limits.CriticalLowLimit >= limits.CriticalHighLimit);
    }

    /// <summary>
    /// Creates an immutable tree from the current hardware readings.
    /// </summary>
    /// <returns>The current sensor tree snapshot.</returns>
    private SensorTreeSnapshot CreateSnapshot()
    {
        List<SensorTreeNodeSnapshot> hardware = new();

        foreach (IHardware item in _computer.Hardware)
        {
            hardware.Add(CreateHardwareNode(item));
        }

        SensorTreeNodeSnapshot computer = new("computer",
            Environment.MachineName,
            SensorTreeNodeKind.Computer,
            null,
            null,
            null,
            null,
            null,
            hardware);

        return new SensorTreeSnapshot(DateTime.Now, new[] { computer });
    }

    /// <summary>
    /// Creates a tree node for a hardware device, its sensors and child devices.
    /// </summary>
    /// <param name="hardware">The hardware device to capture.</param>
    /// <returns>The captured hardware tree node.</returns>
    private SensorTreeNodeSnapshot CreateHardwareNode(IHardware hardware)
    {
        List<SensorTreeNodeSnapshot> children = new();

        foreach (IGrouping<SensorType, ISensor> group in hardware.Sensors
                     .OrderBy(sensor => sensor.SensorType)
                     .ThenBy(sensor => sensor.Index)
                     .GroupBy(sensor => sensor.SensorType))
        {
            List<SensorTreeNodeSnapshot> sensors = new();

            foreach (ISensor sensor in group)
            {
                (string name, bool hidden) = GetDisplayName(sensor);

                // The warning limits of the hardware, or its critical limits if it reports no warning limits.
                ISensorLimits limits = sensor as ISensorLimits;
                ICriticalSensorLimits criticalLimits = sensor as ICriticalSensorLimits;

                float? value = _failedHardware.Contains(hardware.Identifier.ToString()) ? null : sensor.Value;
                RunningStatistics statistics = _statistics.GetOrCreateValue(sensor);
                statistics.Add(value);

                // Only for sensors whose minimum and maximum the hardware library keeps, which it does not for an
                // uptime, for example.
                bool ownRange = _valuesReset && (sensor.Min.HasValue || sensor.Max.HasValue);

                sensors.Add(new SensorTreeNodeSnapshot(sensor.Identifier.ToString(),
                    name,
                    SensorTreeNodeKind.Sensor,
                    null,
                    sensor.SensorType,
                    value,
                    ownRange ? statistics.Min : sensor.Min,
                    ownRange ? statistics.Max : sensor.Max,
                    Array.Empty<SensorTreeNodeSnapshot>(),
                    null,
                    statistics.Average,
                    hidden,
                    limits?.LowLimit ?? PlausibleLow(criticalLimits),
                    limits?.HighLimit ?? PlausibleHigh(criticalLimits),
                    criticalLimits?.CriticalLowLimit,
                    criticalLimits?.CriticalHighLimit,
                    IsTemperatureDifference(sensor),
                    sensor.DefaultName)
                {
                    Parameters = sensor.Parameters.Count == 0
                        ? null
                        : sensor.Parameters.Select(parameter => new SensorParameter(parameter.Name, parameter.Description, parameter.Value, parameter.DefaultValue)).ToList(),
                    Control = GetControl(sensor) is { } control
                        ? new SensorControl(control.MinSoftwareValue, control.MaxSoftwareValue, control.ControlMode == ControlMode.Software ? control.SoftwareValue : null)
                        : null
                });
            }

            children.Add(new SensorTreeNodeSnapshot(hardware.Identifier + "/" + group.Key,
                SensorCategoryName.GetName(group.Key, hardware.HardwareType),
                SensorTreeNodeKind.Category,
                null,
                group.Key,
                null,
                null,
                null,
                sensors));
        }

        foreach (IHardware subHardware in hardware.SubHardware)
        {
            children.Add(CreateHardwareNode(subHardware));
        }

        return new SensorTreeNodeSnapshot(hardware.Identifier.ToString(),
            hardware.Name,
            SensorTreeNodeKind.Hardware,
            hardware.HardwareType,
            null,
            null,
            null,
            null,
            children,
            GetProperties(hardware));
    }

    /// <summary>
    /// Keeps the minimum, maximum and average of the values of a sensor, ignoring missing and infinite values like the
    /// hardware library does for its minimum and maximum.
    /// </summary>
    private sealed class RunningStatistics
    {
        private int _count;
        private double _sum;

        /// <summary>
        /// Gets the lowest value so far, or null if none was available.
        /// </summary>
        public float? Min { get; private set; }

        /// <summary>
        /// Gets the highest value so far, or null if none was available.
        /// </summary>
        public float? Max { get; private set; }

        /// <summary>
        /// Gets the average of all values so far, or null if none was available.
        /// </summary>
        public float? Average => _count > 0 ? (float)(_sum / _count) : null;

        /// <summary>
        /// Adds a value.
        /// </summary>
        /// <param name="value">The value to add, if available.</param>
        public void Add(float? value)
        {
            if (value is not { } reading || !float.IsFinite(reading))
            {
                return;
            }

            _sum += reading;
            _count++;
            Min = Math.Min(Min ?? reading, reading);
            Max = Math.Max(Max ?? reading, reading);
        }
    }

    /// <summary>
    /// Gets the properties of a hardware device, reading them again after <see cref="PropertiesLifetime" />.
    /// </summary>
    /// <param name="hardware">The hardware device.</param>
    /// <returns>The properties.</returns>
    private IReadOnlyDictionary<string, string> GetProperties(IHardware hardware)
    {
        DateTime now = DateTime.UtcNow;

        if (!_properties.TryGetValue(hardware, out CachedProperties cached) || now - cached.Read > PropertiesLifetime)
        {
            cached = new CachedProperties(now, ReadProperties(hardware));
            _properties.AddOrUpdate(hardware, cached);
        }

        return cached.Values;
    }

    /// <summary>
    /// Holds properties with the time they were read.
    /// </summary>
    /// <param name="Read">The time the properties were read.</param>
    /// <param name="Values">The properties.</param>
    private sealed record CachedProperties(DateTime Read, IReadOnlyDictionary<string, string> Values);

    /// <summary>
    /// Reads the static properties of a hardware device.
    /// </summary>
    /// <param name="hardware">The hardware device to query.</param>
    /// <returns>The properties, which are empty if the device cannot be read.</returns>
    private static IReadOnlyDictionary<string, string> ReadProperties(IHardware hardware)
    {
        try
        {
            return new Dictionary<string, string>(hardware.Properties);
        }
        catch (Exception)
        {
            // Not retried, because reading could block a busy device on every update.
            return new Dictionary<string, string>();
        }
    }
}
