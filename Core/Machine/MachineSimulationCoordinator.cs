using JandaliCnc4Axis.Core.Cam;

namespace JandaliCnc4Axis.Core.Machine;

public sealed record MachineSimulationSnapshot(
    bool MotionInhibited,
    string? FaultCode,
    IReadOnlyList<AxisLimitSnapshot> Limits,
    SimulatedHomingSnapshot Homing,
    SimulatedSpindleSnapshot Spindle,
    SimulatedCoolantSnapshot Coolant,
    ProgramExecutionSnapshot Execution);

/// <summary>
/// Simulation-only interlock coordinator. It gates the Phase 20 executor using virtual
/// limit/homing states and routes M3/M4/M5/M7/M8/M9 to virtual state models only.
/// There is deliberately no hardware transport abstraction or device API here.
/// </summary>
public sealed class MachineSimulationCoordinator
{
    private readonly MachineConfiguration _configuration;
    private readonly VirtualIoRegistry _io;
    private readonly ProgramExecutionEngine _execution;
    private readonly MachineLimitMonitor _limits = new();
    private readonly MotionOwnershipArbiter _ownership = new();
    private SimulatedHomingEngine _homing = new();
    private readonly SimulatedSpindle _spindle = new();
    private readonly SimulatedCoolant _coolant = new();
    private bool _motionInhibited;
    private string? _faultCode;
    private IReadOnlyList<AxisLimitSnapshot> _lastLimits = Array.Empty<AxisLimitSnapshot>();

    public MachineSimulationCoordinator(MachineConfiguration configuration,
        VirtualIoRegistry io, ProgramExecutionEngine execution)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        _io = io ?? throw new ArgumentNullException(nameof(io));
        _execution = execution ?? throw new ArgumentNullException(nameof(execution));
        var validation = MachineConfigurationValidator.Validate(configuration);
        if (!validation.IsValid) throw new ArgumentException(string.Join(" ", validation.Errors), nameof(configuration));
        _configuration = configuration;
        _io.Configure(configuration);
        _spindle.Configure(configuration.Spindle, io);
        _coolant.Configure(configuration.Coolant, io);
        RefreshLimits();
    }

    private bool IsHomingActive => _homing.Snapshot.State is SimulatedHomingState.FastSeek or SimulatedHomingState.Backoff or SimulatedHomingState.SlowLatch or SimulatedHomingState.PullOff;

    public VirtualIoRegistry Io => _io;
    public MotionOwnershipSnapshot Ownership => _ownership.Snapshot;

    public bool IsAxisEnabled(MachineAxis axis) =>
        _configuration.Axes.Any(settings => settings.Axis == axis && settings.Enabled);

    public bool IsPositionWithinConfiguredTravel(ToolpathPosition position)
    {
        if (!double.IsFinite(position.X) || !double.IsFinite(position.Y) ||
            !double.IsFinite(position.Z) || (position.A.HasValue && !double.IsFinite(position.A.Value)))
            return false;

        foreach (var settings in _configuration.Axes.Where(axis => axis.Enabled))
        {
            var value = settings.Axis switch
            {
                MachineAxis.X => position.X,
                MachineAxis.Y => position.Y,
                MachineAxis.Z => position.Z,
                MachineAxis.A => position.A ?? 0,
                _ => double.NaN
            };
            if (!double.IsFinite(value) ||
                (settings.TravelMinimum.HasValue && value < settings.TravelMinimum.Value) ||
                (settings.TravelMaximum.HasValue && value > settings.TravelMaximum.Value))
                return false;
        }
        return true;
    }
    public bool MotionPermitted => !_motionInhibited && !IsHomingActive &&
        _ownership.Snapshot.Owner != SimulationMotionOwner.Faulted;

    /// <summary>Acquire the shared simulation pipeline for MDI, Jog or MPG; no request is queued.</summary>
    public MotionOwnershipResult TryAcquireManualMotion(SimulationMotionOwner owner)
    {
        RefreshLimits();
        if (_motionInhibited)
            return MotionOwnershipResult.Faulted;
        if (owner is not (SimulationMotionOwner.Mdi or SimulationMotionOwner.Jog or SimulationMotionOwner.Mpg))
            return MotionOwnershipResult.InvalidOwner;
        if (IsHomingActive)
            return MotionOwnershipResult.Busy;
        return _ownership.TryAcquire(owner);
    }

    public MotionOwnershipResult ReleaseManualMotion(SimulationMotionOwner owner)
    {
        if (owner is not (SimulationMotionOwner.Mdi or SimulationMotionOwner.Jog or SimulationMotionOwner.Mpg))
            return MotionOwnershipResult.InvalidOwner;
        return _ownership.Release(owner);
    }

    public MachineSimulationSnapshot Snapshot => new(_motionInhibited, _faultCode, _lastLimits,
        _homing.Snapshot, _spindle.Snapshot, _coolant.Snapshot, _execution.Snapshot);

    public MachineSimulationSnapshot RefreshSafety()
    {
        RefreshLimits();
        return Snapshot;
    }

    public void SetVirtualInput(string portId, int pinNumber, bool active)
    {
        _io.SetSimulatedInput(portId, pinNumber, active);
        RefreshLimits();
    }

    public bool StartHoming(MachineAxis axis)
    {
        RefreshLimits();
        if (_motionInhibited || _execution.Snapshot.State is ProgramExecutionState.Running or ProgramExecutionState.HoldPending)
            return false;
        var settings = _configuration.Axes.SingleOrDefault(a => a.Axis == axis && a.Enabled);
        if (settings is null) return false;
        var ownership = _ownership.TryAcquire(SimulationMotionOwner.Homing);
        if (ownership is not (MotionOwnershipResult.Acquired or MotionOwnershipResult.AlreadyOwned))
            return false;
        var started = _homing.Start(settings, _io);
        if (!started)
        {
            _ownership.Release(SimulationMotionOwner.Homing);
            LatchFault("HOMING_START_FAILED");
        }
        return started;
    }

    public SimulatedHomingSnapshot AbortHoming()
    {
        var state = _homing.Snapshot.State;
        if (state is SimulatedHomingState.FastSeek or SimulatedHomingState.Backoff or
            SimulatedHomingState.SlowLatch or SimulatedHomingState.PullOff)
        {
            var result = _homing.Abort();
            LatchFault("HOMING_ABORTED");
            return result;
        }
        return _homing.Snapshot;
    }

    public SimulatedHomingSnapshot AdvanceHoming()
    {
        var result = _homing.Advance();
        if (result.State is SimulatedHomingState.Faulted or SimulatedHomingState.Aborted)
            LatchFault(result.State == SimulatedHomingState.Faulted ? "HOMING_FAILED" : "HOMING_ABORTED");
        else if (result.State == SimulatedHomingState.Completed)
            _ownership.Release(SimulationMotionOwner.Homing);
        return result;
    }

    public ProgramExecutionCommandResult CycleStart()
    {
        RefreshLimits();
        if (_motionInhibited || IsHomingActive)
            return ProgramExecutionCommandResult.RejectedInvalidState;
        var ownership = _ownership.TryAcquire(SimulationMotionOwner.Program);
        if (ownership is not (MotionOwnershipResult.Acquired or MotionOwnershipResult.AlreadyOwned))
            return ProgramExecutionCommandResult.RejectedInvalidState;
        var result = _execution.CycleStart();
        if (result is not (ProgramExecutionCommandResult.Accepted or ProgramExecutionCommandResult.AlreadyInRequestedState))
            _ownership.Release(SimulationMotionOwner.Program);
        return result;
    }

    public ProgramExecutionCommandResult Resume()
    {
        RefreshLimits();
        return _motionInhibited || IsHomingActive ||
            _ownership.Snapshot.Owner != SimulationMotionOwner.Program
            ? ProgramExecutionCommandResult.RejectedInvalidState
            : _execution.Resume();
    }

    public ProgramExecutionSnapshot AdvanceExecution()
    {
        RefreshLimits();
        if (_motionInhibited || IsHomingActive) return _execution.Snapshot;
        var snapshot = _execution.Advance();
        if (snapshot.State is ProgramExecutionState.Completed or ProgramExecutionState.Stopped or ProgramExecutionState.Faulted)
            _ownership.Release(SimulationMotionOwner.Program);
        return snapshot;
    }

    public ProgramExecutionCommandResult FeedHold() => _execution.FeedHold();

    /// <summary>STOP terminates the program independently; it does not clear a machine fault.</summary>
    public ProgramExecutionCommandResult Stop()
    {
        var result = _execution.Stop();
        if (result is ProgramExecutionCommandResult.Accepted or ProgramExecutionCommandResult.AlreadyInRequestedState)
            _ownership.StopActive();
        return result;
    }

    /// <summary>
    /// Explicit Reset is the only operation that clears a latched simulation interlock.
    /// Reset is refused while any virtual hard limit remains active.
    /// </summary>
    public ProgramExecutionCommandResult Reset()
    {
        RefreshLimits();
        if (_lastLimits.Any(x => x.MinimumActive || x.MaximumActive || x.Contradictory) || IsHomingActive)
            return ProgramExecutionCommandResult.RejectedInvalidState;
        var currentOwner = _ownership.Snapshot.Owner;
        if (currentOwner is SimulationMotionOwner.Mdi or SimulationMotionOwner.Jog or SimulationMotionOwner.Mpg or SimulationMotionOwner.Homing)
            return ProgramExecutionCommandResult.RejectedInvalidState;
        var result = _execution.Reset();
        if (result == ProgramExecutionCommandResult.RejectedInvalidProgram)
            result = ProgramExecutionCommandResult.Accepted;
        if (result == ProgramExecutionCommandResult.Accepted)
        {
            if (currentOwner == SimulationMotionOwner.Faulted &&
                _ownership.TryResetFault(true) != MotionOwnershipResult.Released)
                return ProgramExecutionCommandResult.RejectedInvalidState;
            if (currentOwner == SimulationMotionOwner.Program)
                _ownership.Release(SimulationMotionOwner.Program);
            _motionInhibited = false;
            _faultCode = null;
            _homing = new SimulatedHomingEngine();
        }
        return result;
    }

    public bool ApplySpindleMCode(int mCode, double? rpm)
    {
        return mCode switch
        {
            3 => _spindle.Command(SimulatedSpindleDirection.Clockwise, rpm ?? 0),
            4 => _spindle.Command(SimulatedSpindleDirection.CounterClockwise, rpm ?? 0),
            5 => StopSpindle(),
            _ => false
        };
    }

    public bool ApplyCoolantMCode(int mCode) => mCode switch
    {
        7 => _coolant.Set(_coolant.Snapshot.FloodOn, true),
        8 => _coolant.Set(true, _coolant.Snapshot.MistOn),
        9 => StopCoolant(),
        _ => false
    };

    public SimulatedSpindleSnapshot AdvanceSpindle(TimeSpan elapsed) => _spindle.AdvanceTime(elapsed);

    private bool StopSpindle()
    {
        _spindle.Stop();
        return true;
    }

    private bool StopCoolant()
    {
        _coolant.Off();
        return true;
    }

    private void RefreshLimits()
    {
        _lastLimits = _limits.Evaluate(_configuration, _io);
        var active = _lastLimits.FirstOrDefault(x => x.MinimumActive || x.MaximumActive || x.Contradictory);
        if (active is not null)
            LatchFault(active.FaultCode ?? "LIMIT_FAULT");
    }

    private void LatchFault(string code)
    {
        if (_motionInhibited) return;
        _motionInhibited = true;
        _faultCode = code;
        _ownership.LatchFault(code);
        if (_execution.Snapshot.State is ProgramExecutionState.Running or ProgramExecutionState.HoldPending)
            _execution.Stop();
        if (_homing.Snapshot.State is SimulatedHomingState.FastSeek or SimulatedHomingState.Backoff or
            SimulatedHomingState.SlowLatch or SimulatedHomingState.PullOff)
            _homing.Abort("Simulation interlock fault: " + code);
    }
}
