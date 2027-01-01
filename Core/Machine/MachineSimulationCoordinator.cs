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
    public bool MotionPermitted => !_motionInhibited && !IsHomingActive;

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
        var started = _homing.Start(settings, _io);
        if (!started) LatchFault("HOMING_START_FAILED");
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
        return result;
    }

    public ProgramExecutionCommandResult CycleStart()
    {
        RefreshLimits();
        return _motionInhibited || IsHomingActive
            ? ProgramExecutionCommandResult.RejectedInvalidState
            : _execution.CycleStart();
    }

    public ProgramExecutionCommandResult Resume()
    {
        RefreshLimits();
        return _motionInhibited || IsHomingActive
            ? ProgramExecutionCommandResult.RejectedInvalidState
            : _execution.Resume();
    }

    public ProgramExecutionSnapshot AdvanceExecution()
    {
        RefreshLimits();
        if (_motionInhibited || IsHomingActive) return _execution.Snapshot;
        var snapshot = _execution.Advance();
        return snapshot;
    }

    public ProgramExecutionCommandResult FeedHold() => _execution.FeedHold();

    /// <summary>STOP terminates the program independently; it does not clear a machine fault.</summary>
    public ProgramExecutionCommandResult Stop() => _execution.Stop();

    /// <summary>
    /// Explicit Reset is the only operation that clears a latched simulation interlock.
    /// Reset is refused while any virtual hard limit remains active.
    /// </summary>
    public ProgramExecutionCommandResult Reset()
    {
        RefreshLimits();
        if (_lastLimits.Any(x => x.MinimumActive || x.MaximumActive || x.Contradictory))
            return ProgramExecutionCommandResult.RejectedInvalidState;
        var result = _execution.Reset();
        if (result == ProgramExecutionCommandResult.RejectedInvalidProgram)
            result = ProgramExecutionCommandResult.Accepted;
        if (result == ProgramExecutionCommandResult.Accepted)
        {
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
        if (_execution.Snapshot.State is ProgramExecutionState.Running or ProgramExecutionState.HoldPending)
            _execution.Stop();
        if (_homing.Snapshot.State is SimulatedHomingState.FastSeek or SimulatedHomingState.Backoff or
            SimulatedHomingState.SlowLatch or SimulatedHomingState.PullOff)
            _homing.Abort("Simulation interlock fault: " + code);
    }
}
