using System.Collections.ObjectModel;

namespace JandaliCnc4Axis.Core.Machine;

public enum MachineAxis { X, Y, Z, A }
public enum MachineUnits { Millimeters, Inches }
public enum MachineAxisMode { ThreeAxis, FourAxis }
public enum VirtualPinDirection { Input, Output }
public enum VirtualSignalRole
{
    GenericInput, Home, MinimumLimit, MaximumLimit, EmergencyStop,
    GenericOutput, SpindleEnable, CoolantFlood, CoolantMist
}
public enum VirtualActiveLevel { High, Low }

public sealed record VirtualPinAssignment
{
    public string PortId { get; init; } = "VPORT1";
    public int PinNumber { get; init; }
    public VirtualPinDirection Direction { get; init; }
    public VirtualSignalRole Role { get; init; }
    public VirtualActiveLevel ActiveLevel { get; init; } = VirtualActiveLevel.High;
    public bool Inverted { get; init; }
    public int DebounceMilliseconds { get; init; }
}

public sealed record AxisMachineConfiguration
{
    public MachineAxis Axis { get; init; }
    public bool Enabled { get; init; } = true;
    public double? TravelMinimum { get; init; }
    public double? TravelMaximum { get; init; }
    public double HomingSeekVelocity { get; init; } = 100;
    public double HomingLatchVelocity { get; init; } = 20;
    public double HomingPullOff { get; init; } = 2;
    public bool HomeTowardMinimum { get; init; } = true;
}

public sealed record SpindleSimulationConfiguration
{
    public bool Enabled { get; init; }
    public double MinimumRpm { get; init; }
    public double MaximumRpm { get; init; } = 12000;
    public int AtSpeedDelayMilliseconds { get; init; }
}

public sealed record CoolantSimulationConfiguration
{
    public bool FloodEnabled { get; init; } = true;
    public bool MistEnabled { get; init; } = true;
}

public sealed record MachineConfiguration
{
    public int SchemaVersion { get; init; } = 1;
    public string MachineId { get; init; } = "JANDALI-SIM-01";
    public string DisplayName { get; init; } = "JANDALI CNC — Simulation";
    public MachineUnits Units { get; init; } = MachineUnits.Millimeters;
    public MachineAxisMode AxisMode { get; init; } = MachineAxisMode.ThreeAxis;
    public IReadOnlyList<AxisMachineConfiguration> Axes { get; init; } =
        new[] { new AxisMachineConfiguration { Axis = MachineAxis.X },
                new AxisMachineConfiguration { Axis = MachineAxis.Y },
                new AxisMachineConfiguration { Axis = MachineAxis.Z },
                new AxisMachineConfiguration { Axis = MachineAxis.A, Enabled = false } };
    public IReadOnlyList<VirtualPinAssignment> Pins { get; init; } = Array.Empty<VirtualPinAssignment>();
    public SpindleSimulationConfiguration Spindle { get; init; } = new();
    public CoolantSimulationConfiguration Coolant { get; init; } = new();
}

public sealed record MachineConfigurationValidation(bool IsValid, IReadOnlyList<string> Errors);

public static class MachineConfigurationValidator
{
    public static MachineConfigurationValidation Validate(MachineConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var errors = new List<string>();
        if (configuration.SchemaVersion != 1) errors.Add("Unsupported machine configuration schema version.");
        if (string.IsNullOrWhiteSpace(configuration.MachineId)) errors.Add("MachineId is required.");
        if (string.IsNullOrWhiteSpace(configuration.DisplayName)) errors.Add("DisplayName is required.");
        if (configuration.Axes is null) errors.Add("Axes collection is required.");
        else
        {
            if (configuration.Axes.Select(a => a.Axis).Distinct().Count() != configuration.Axes.Count)
                errors.Add("Axis identifiers must be unique.");
            foreach (var axis in configuration.Axes)
            {
                if (!ValidOptionalRange(axis.TravelMinimum, axis.TravelMaximum))
                    errors.Add($"{axis.Axis}: travel minimum/maximum must both be finite and minimum must be less than maximum.");
                if (!PositiveFinite(axis.HomingSeekVelocity) || !PositiveFinite(axis.HomingLatchVelocity) ||
                    !PositiveFinite(axis.HomingPullOff))
                    errors.Add($"{axis.Axis}: homing velocities and pull-off must be finite and greater than zero.");
            }
            if (!configuration.Axes.Any(a => a.Axis == MachineAxis.X && a.Enabled) ||
                !configuration.Axes.Any(a => a.Axis == MachineAxis.Y && a.Enabled) ||
                !configuration.Axes.Any(a => a.Axis == MachineAxis.Z && a.Enabled))
                errors.Add("Enabled X, Y and Z axes are required.");
            var aEnabled = configuration.Axes.Any(a => a.Axis == MachineAxis.A && a.Enabled);
            if (configuration.AxisMode == MachineAxisMode.ThreeAxis && aEnabled)
                errors.Add("A axis cannot be enabled in ThreeAxis mode.");
            if (configuration.AxisMode == MachineAxisMode.FourAxis && !aEnabled)
                errors.Add("FourAxis mode requires the A axis to be enabled.");
        }

        if (configuration.Pins is null) errors.Add("Pins collection is required.");
        else
        {
            if (configuration.Pins.Any(p => string.IsNullOrWhiteSpace(p.PortId) || p.PinNumber < 0))
                errors.Add("Every virtual pin requires a port identifier and a non-negative pin number.");
            if (configuration.Pins.Any(p => p.DebounceMilliseconds < 0 || p.DebounceMilliseconds > 10000))
                errors.Add("Pin debounce must be between 0 and 10000 milliseconds.");
            if (configuration.Pins.GroupBy(p => (p.PortId.Trim().ToUpperInvariant(), p.PinNumber)).Any(g => g.Count() > 1))
                errors.Add("A virtual port pin can have only one assignment.");
            foreach (var pin in configuration.Pins)
            {
                var inputRole = pin.Role is VirtualSignalRole.GenericInput or VirtualSignalRole.Home or
                    VirtualSignalRole.MinimumLimit or VirtualSignalRole.MaximumLimit or VirtualSignalRole.EmergencyStop;
                if (inputRole && pin.Direction != VirtualPinDirection.Input)
                    errors.Add($"{pin.Role} must be assigned to an input pin.");
                var outputRole = pin.Role is VirtualSignalRole.GenericOutput or VirtualSignalRole.SpindleEnable or
                    VirtualSignalRole.CoolantFlood or VirtualSignalRole.CoolantMist;
                if (outputRole && pin.Direction != VirtualPinDirection.Output)
                    errors.Add($"{pin.Role} must be assigned to an output pin.");
            }
        }

        if (configuration.Spindle is null)
            errors.Add("Spindle simulation configuration is required.");
        else if (!ValidNonNegativeFinite(configuration.Spindle.MinimumRpm) ||
            !ValidNonNegativeFinite(configuration.Spindle.MaximumRpm) ||
            configuration.Spindle.MaximumRpm < configuration.Spindle.MinimumRpm ||
            configuration.Spindle.AtSpeedDelayMilliseconds < 0)
            errors.Add("Spindle simulation RPM bounds or at-speed delay are invalid.");
        if (configuration.Coolant is null)
            errors.Add("Coolant simulation configuration is required.");

        return new MachineConfigurationValidation(errors.Count == 0, new ReadOnlyCollection<string>(errors));
    }

    private static bool PositiveFinite(double value) => double.IsFinite(value) && value > 0;
    private static bool ValidNonNegativeFinite(double value) => double.IsFinite(value) && value >= 0;
    private static bool ValidOptionalRange(double? minimum, double? maximum) =>
        minimum is null && maximum is null ||
        minimum is not null && maximum is not null &&
        double.IsFinite(minimum.Value) && double.IsFinite(maximum.Value) && minimum.Value < maximum.Value;
}

public sealed record VirtualIoEvent(DateTimeOffset Timestamp, string PortId, int PinNumber,
    VirtualPinDirection Direction, bool ElectricalHigh, string Source);

/// <summary>In-memory virtual I/O only. It has no transport, driver, device or hardware dependency.</summary>
public sealed class VirtualIoRegistry
{
    private readonly Dictionary<(string Port, int Pin), VirtualPinAssignment> _assignments = new();
    private readonly Dictionary<(string Port, int Pin), bool> _levels = new();
    private readonly List<VirtualIoEvent> _history = new();

    public IReadOnlyList<VirtualIoEvent> History => _history.AsReadOnly();

    public void Configure(MachineConfiguration configuration)
    {
        var validation = MachineConfigurationValidator.Validate(configuration);
        if (!validation.IsValid)
            throw new ArgumentException(string.Join(" ", validation.Errors), nameof(configuration));

        _assignments.Clear();
        _levels.Clear();
        _history.Clear();
        foreach (var assignment in configuration.Pins)
        {
            var key = Key(assignment.PortId, assignment.PinNumber);
            _assignments.Add(key, assignment);
            _levels.Add(key, assignment.ActiveLevel == VirtualActiveLevel.Low);
        }
    }

    public bool ReadInput(string portId, int pinNumber)
    {
        var key = Key(portId, pinNumber);
        var assignment = Require(key, VirtualPinDirection.Input);
        return IsActive(assignment, _levels[key]);
    }

    /// <summary>Test/simulator input injection; cannot write to an output pin.</summary>
    public void SetSimulatedInput(string portId, int pinNumber, bool active)
    {
        var key = Key(portId, pinNumber);
        var assignment = Require(key, VirtualPinDirection.Input);
        var logicalActive = assignment.Inverted ? !active : active;
        var electricalHigh = logicalActive
            ? assignment.ActiveLevel == VirtualActiveLevel.High
            : assignment.ActiveLevel == VirtualActiveLevel.Low;
        _levels[key] = electricalHigh;
        _history.Add(new VirtualIoEvent(DateTimeOffset.UtcNow, assignment.PortId, pinNumber,
            VirtualPinDirection.Input, electricalHigh, "SIMULATOR"));
    }

    /// <summary>Writes virtual output state only; no physical output path exists.</summary>
    public void WriteOutput(string portId, int pinNumber, bool active)
    {
        var key = Key(portId, pinNumber);
        var assignment = Require(key, VirtualPinDirection.Output);
        var logicalActive = assignment.Inverted ? !active : active;
        var electricalHigh = logicalActive
            ? assignment.ActiveLevel == VirtualActiveLevel.High
            : assignment.ActiveLevel == VirtualActiveLevel.Low;
        _levels[key] = electricalHigh;
        _history.Add(new VirtualIoEvent(DateTimeOffset.UtcNow, assignment.PortId, pinNumber,
            VirtualPinDirection.Output, electricalHigh, "SIMULATION"));
    }

    public bool ReadOutput(string portId, int pinNumber)
    {
        var key = Key(portId, pinNumber);
        var assignment = Require(key, VirtualPinDirection.Output);
        return IsActive(assignment, _levels[key]) ^ assignment.Inverted;
    }

    private VirtualPinAssignment Require((string Port, int Pin) key, VirtualPinDirection direction)
    {
        if (!_assignments.TryGetValue(key, out var assignment))
            throw new InvalidOperationException("Virtual pin is not configured.");
        if (assignment.Direction != direction)
            throw new InvalidOperationException("Virtual pin direction mismatch.");
        return assignment;
    }

    private static bool IsActive(VirtualPinAssignment assignment, bool electricalHigh) =>
        (electricalHigh == (assignment.ActiveLevel == VirtualActiveLevel.High)) ^ assignment.Inverted;

    private static (string Port, int Pin) Key(string portId, int pinNumber) =>
        (portId.Trim().ToUpperInvariant(), pinNumber);
}
