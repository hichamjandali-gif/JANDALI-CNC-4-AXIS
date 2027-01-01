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
    public MachineAxis? Axis { get; init; }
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
        if (!Enum.IsDefined(configuration.Units)) errors.Add("Machine units value is invalid.");
        if (!Enum.IsDefined(configuration.AxisMode)) errors.Add("Machine axis mode value is invalid.");
        if (configuration.Axes is null) errors.Add("Axes collection is required.");
        else if (configuration.Axes.Any(axis => axis is null))
            errors.Add("Axes collection cannot contain null entries.");
        else
        {
            if (configuration.Axes.Select(a => a.Axis).Distinct().Count() != configuration.Axes.Count)
                errors.Add("Axis identifiers must be unique.");
            if (configuration.Axes.Any(a => !Enum.IsDefined(a.Axis)))
                errors.Add("Axis collection contains an unknown axis value.");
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
        else if (configuration.Pins.Any(pin => pin is null))
            errors.Add("Pins collection cannot contain null entries.");
        else
        {
            if (configuration.Pins.Any(p => !Enum.IsDefined(p.Direction) || !Enum.IsDefined(p.Role) ||
                !Enum.IsDefined(p.ActiveLevel) || (p.Axis.HasValue && !Enum.IsDefined(p.Axis.Value))))
                errors.Add("Virtual pin contains an unknown direction, role, active level or axis value.");
            if (configuration.Pins.Any(p => string.IsNullOrWhiteSpace(p.PortId) || p.PinNumber < 0))
                errors.Add("Every virtual pin requires a port identifier and a non-negative pin number.");
            if (configuration.Pins.Any(p => p.DebounceMilliseconds < 0 || p.DebounceMilliseconds > 10000))
                errors.Add("Pin debounce must be between 0 and 10000 milliseconds.");
            if (configuration.Pins.GroupBy(p => (p.PortId.Trim().ToUpperInvariant(), p.PinNumber)).Any(g => g.Count() > 1))
                errors.Add("A virtual port pin can have only one assignment.");
            foreach (var pin in configuration.Pins)
            {
                var axisRole = pin.Role is VirtualSignalRole.Home or VirtualSignalRole.MinimumLimit or VirtualSignalRole.MaximumLimit;
                if (axisRole && pin.Axis is null)
                    errors.Add($"{pin.Role} requires an axis assignment.");
                if (!axisRole && pin.Axis is not null)
                    errors.Add($"{pin.Role} cannot have an axis assignment.");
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
            configuration.Spindle.AtSpeedDelayMilliseconds < 0 ||
            configuration.Spindle.AtSpeedDelayMilliseconds > 600000)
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
            _levels.Add(key, (assignment.ActiveLevel == VirtualActiveLevel.High) == assignment.Inverted);
        }
    }

    public bool ReadInput(string portId, int pinNumber)
    {
        var key = Key(portId, pinNumber);
        var assignment = Require(key, VirtualPinDirection.Input);
        return IsActive(assignment, _levels[key]);
    }

    public bool HasInputRole(MachineAxis axis, VirtualSignalRole role) =>
        _assignments.Values.Any(p => p.Direction == VirtualPinDirection.Input && p.Axis == axis && p.Role == role);

    public bool HasOutputRole(VirtualSignalRole role) =>
        _assignments.Values.Any(p => p.Direction == VirtualPinDirection.Output && p.Role == role);

    public void WriteOutputRole(VirtualSignalRole role, bool active)
    {
        var assignment = _assignments.Values.SingleOrDefault(p =>
            p.Direction == VirtualPinDirection.Output && p.Role == role);
        if (assignment is null) throw new InvalidOperationException($"Virtual output role {role} is not configured.");
        WriteOutput(assignment.PortId, assignment.PinNumber, active);
    }

    public bool ReadInputRole(MachineAxis axis, VirtualSignalRole role)
    {
        var assignment = _assignments.Values.SingleOrDefault(p =>
            p.Direction == VirtualPinDirection.Input && p.Axis == axis && p.Role == role);
        if (assignment is null) throw new InvalidOperationException($"Virtual input role {role} for axis {axis} is not configured.");
        return IsActive(assignment, _levels[Key(assignment.PortId, assignment.PinNumber)]);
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


public sealed record AxisLimitSnapshot(MachineAxis Axis, bool MinimumActive, bool MaximumActive,
    bool Contradictory, bool MotionInhibited, string? FaultCode);

/// <summary>Evaluates simulated hard-limit inputs. It never commands or moves an axis.</summary>
public sealed class MachineLimitMonitor
{
    public IReadOnlyList<AxisLimitSnapshot> Evaluate(MachineConfiguration configuration, VirtualIoRegistry io)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(io);
        var results = new List<AxisLimitSnapshot>();
        foreach (var axis in configuration.Axes.Where(a => a.Enabled))
        {
            var min = io.HasInputRole(axis.Axis, VirtualSignalRole.MinimumLimit) &&
                io.ReadInputRole(axis.Axis, VirtualSignalRole.MinimumLimit);
            var max = io.HasInputRole(axis.Axis, VirtualSignalRole.MaximumLimit) &&
                io.ReadInputRole(axis.Axis, VirtualSignalRole.MaximumLimit);
            var contradictory = min && max;
            results.Add(new AxisLimitSnapshot(axis.Axis, min, max, contradictory,
                min || max || contradictory, contradictory ? "CONTRADICTORY_LIMITS" :
                min ? "MINIMUM_LIMIT_ACTIVE" : max ? "MAXIMUM_LIMIT_ACTIVE" : null));
        }
        return results.AsReadOnly();
    }
}

public enum SimulatedHomingState { Idle, FastSeek, Backoff, SlowLatch, PullOff, Completed, Aborted, Faulted }

public sealed record SimulatedHomingSnapshot(MachineAxis Axis, SimulatedHomingState State,
    double? ReferencePosition, string? Message);

/// <summary>Deterministic input-driven homing state machine for simulation only.</summary>
public sealed class SimulatedHomingEngine
{
    private AxisMachineConfiguration? _axis;
    private VirtualIoRegistry? _io;
    private SimulatedHomingState _state = SimulatedHomingState.Idle;
    private string? _message;

    public SimulatedHomingSnapshot Snapshot => new(_axis?.Axis ?? MachineAxis.X, _state,
        _state == SimulatedHomingState.Completed ? 0.0 : null, _message);

    public bool Start(AxisMachineConfiguration axis, VirtualIoRegistry io)
    {
        ArgumentNullException.ThrowIfNull(axis);
        ArgumentNullException.ThrowIfNull(io);
        if (!axis.Enabled || !io.HasInputRole(axis.Axis, VirtualSignalRole.Home))
        {
            _state = SimulatedHomingState.Faulted;
            _message = "Enabled axis and configured virtual Home input are required.";
            return false;
        }
        _axis = axis;
        _io = io;
        _state = SimulatedHomingState.FastSeek;
        _message = "Simulation: fast seek is waiting for the virtual Home input.";
        return true;
    }

    public SimulatedHomingSnapshot Advance()
    {
        if (_axis is null || _io is null || _state is SimulatedHomingState.Idle or
            SimulatedHomingState.Completed or SimulatedHomingState.Aborted or SimulatedHomingState.Faulted)
            return Snapshot;

        bool home;
        try { home = _io.ReadInputRole(_axis.Axis, VirtualSignalRole.Home); }
        catch (InvalidOperationException ex)
        {
            _state = SimulatedHomingState.Faulted;
            _message = ex.Message;
            return Snapshot;
        }

        _state = _state switch
        {
            SimulatedHomingState.FastSeek when home => SimulatedHomingState.Backoff,
            SimulatedHomingState.Backoff when !home => SimulatedHomingState.SlowLatch,
            SimulatedHomingState.SlowLatch when home => SimulatedHomingState.PullOff,
            SimulatedHomingState.PullOff when !home => SimulatedHomingState.Completed,
            _ => _state
        };
        _message = _state switch
        {
            SimulatedHomingState.Backoff => "Simulation: Home detected; back-off waiting for release.",
            SimulatedHomingState.SlowLatch => "Simulation: switch released; slow latch waiting for Home.",
            SimulatedHomingState.PullOff => "Simulation: latch detected; final pull-off waiting for release.",
            SimulatedHomingState.Completed => "Simulation homing complete; reference position set to zero.",
            _ => "Simulation homing is waiting for the virtual Home input."
        };
        return Snapshot;
    }

    public SimulatedHomingSnapshot Abort(string reason = "Simulation homing aborted by operator.")
    {
        if (_state is not (SimulatedHomingState.Completed or SimulatedHomingState.Idle))
        {
            _state = SimulatedHomingState.Aborted;
            _message = reason;
        }
        return Snapshot;
    }
}


public enum SimulatedSpindleDirection { Off, Clockwise, CounterClockwise }
public sealed record SimulatedSpindleSnapshot(SimulatedSpindleDirection Direction, double CommandedRpm,
    bool AtSpeed, string? Message);

/// <summary>Spindle command/state model. It only updates virtual state and virtual output pins.</summary>
public sealed class SimulatedSpindle
{
    private SpindleSimulationConfiguration _configuration = new();
    private VirtualIoRegistry? _io;
    private double _elapsedAtSpeedMilliseconds;
    private SimulatedSpindleDirection _direction;
    private double _rpm;
    private bool _atSpeed;

    public SimulatedSpindleSnapshot Snapshot => new(_direction, _rpm, _atSpeed,
        _direction == SimulatedSpindleDirection.Off ? "Simulation spindle is stopped." :
        _atSpeed ? "Simulation spindle is at commanded speed." : "Simulation spindle is accelerating.");

    public void Configure(SpindleSimulationConfiguration configuration, VirtualIoRegistry io)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(io);
        _configuration = configuration;
        _io = io;
        Stop();
    }

    public bool Command(SimulatedSpindleDirection direction, double rpm)
    {
        if (_io is null || !_configuration.Enabled || !double.IsFinite(rpm) ||
            (direction == SimulatedSpindleDirection.Off && rpm != 0) ||
            (direction != SimulatedSpindleDirection.Off &&
                (rpm <= 0 || rpm < _configuration.MinimumRpm || rpm > _configuration.MaximumRpm)))
            return false;

        _direction = direction;
        _rpm = direction == SimulatedSpindleDirection.Off ? 0 : rpm;
        _elapsedAtSpeedMilliseconds = 0;
        _atSpeed = direction == SimulatedSpindleDirection.Off ||
            _configuration.AtSpeedDelayMilliseconds == 0;
        if (_io.HasOutputRole(VirtualSignalRole.SpindleEnable))
            _io.WriteOutputRole(VirtualSignalRole.SpindleEnable, direction != SimulatedSpindleDirection.Off);
        return true;
    }

    public SimulatedSpindleSnapshot AdvanceTime(TimeSpan elapsed)
    {
        if (elapsed < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(elapsed));
        if (_direction != SimulatedSpindleDirection.Off && !_atSpeed)
        {
            _elapsedAtSpeedMilliseconds += elapsed.TotalMilliseconds;
            _atSpeed = _elapsedAtSpeedMilliseconds >= _configuration.AtSpeedDelayMilliseconds;
        }
        return Snapshot;
    }

    public void Stop()
    {
        _direction = SimulatedSpindleDirection.Off;
        _rpm = 0;
        _atSpeed = true;
        _elapsedAtSpeedMilliseconds = 0;
        if (_io?.HasOutputRole(VirtualSignalRole.SpindleEnable) == true)
            _io.WriteOutputRole(VirtualSignalRole.SpindleEnable, false);
    }
}

public sealed record SimulatedCoolantSnapshot(bool FloodOn, bool MistOn);

/// <summary>Flood/mist coolant state with optional virtual output pin updates only.</summary>
public sealed class SimulatedCoolant
{
    private CoolantSimulationConfiguration _configuration = new();
    private VirtualIoRegistry? _io;
    private bool _flood;
    private bool _mist;

    public SimulatedCoolantSnapshot Snapshot => new(_flood, _mist);

    public void Configure(CoolantSimulationConfiguration configuration, VirtualIoRegistry io)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(io);
        _configuration = configuration;
        _io = io;
        Set(false, false);
    }

    public bool Set(bool flood, bool mist)
    {
        if (_io is null || (flood && !_configuration.FloodEnabled) ||
            (mist && !_configuration.MistEnabled))
            return false;
        _flood = flood;
        _mist = mist;
        if (_io.HasOutputRole(VirtualSignalRole.CoolantFlood))
            _io.WriteOutputRole(VirtualSignalRole.CoolantFlood, flood);
        if (_io.HasOutputRole(VirtualSignalRole.CoolantMist))
            _io.WriteOutputRole(VirtualSignalRole.CoolantMist, mist);
        return true;
    }

    public void Off() => Set(false, false);
}
