using JandaliCnc4Axis.Core.Cam;

namespace JandaliCnc4Axis.Core.Machine;

public enum ManualMotionCommandResult
{
    Accepted,
    Busy,
    RejectedInvalidRequest,
    RejectedUnsafe,
    RejectedPlanner,
    Completed,
    Stopped,
    Idle
}

public sealed record ManualMotionSnapshot(
    bool Active,
    SimulationMotionOwner Owner,
    ToolpathPosition Position,
    int NextSampleIndex,
    int SampleCount,
    string? Message);

/// <summary>
/// Deterministic incremental Jog and simulated MPG executor. Every move is planned by
/// Phase 21 MotionPlanner and must claim the Phase 22/23 simulation ownership gate.
/// This class has no physical I/O or continuous hardware input.
/// </summary>
public sealed class ManualMotionEngine
{
    private readonly MachineSimulationCoordinator _coordinator;
    private readonly MotionPlannerOptions _plannerOptions;
    private readonly object _sync = new();
    private ToolpathPosition _position;
    private IReadOnlyList<MotionPlanSample> _samples = Array.Empty<MotionPlanSample>();
    private SimulationMotionOwner _owner = SimulationMotionOwner.None;
    private int _nextSampleIndex;
    private bool _active;
    private string? _message;
    private bool _continuousJog;
    private bool _continuousStopRequested;
    private MotionAxis _continuousAxis;
    private int _continuousDirection;
    private double _continuousStep;
    private double _continuousFeedRate;

    public ManualMotionEngine(MachineSimulationCoordinator coordinator,
        MotionPlannerOptions plannerOptions, ToolpathPosition initialPosition)
    {
        _coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
        _plannerOptions = plannerOptions ?? throw new ArgumentNullException(nameof(plannerOptions));
        if (!Finite(initialPosition))
            throw new ArgumentException("Initial machine position must be finite.", nameof(initialPosition));
        _position = initialPosition;
    }

    public ManualMotionSnapshot Snapshot
    {
        get
        {
            lock (_sync)
                return new ManualMotionSnapshot(_active, _owner, _position,
                    _nextSampleIndex, _samples.Count, _message);
        }
    }

    /// <summary>Synchronize the manual DRO origin after another exclusive simulation owner completes.</summary>
    public bool SynchronizePosition(ToolpathPosition position)
    {
        if (!Finite(position)) return false;
        lock (_sync)
        {
            if (_active || _owner != SimulationMotionOwner.None ||
                !_coordinator.IsPositionWithinConfiguredTravel(position))
                return false;
            _position = position;
            return true;
        }
    }

    public ManualMotionCommandResult StartJogIncrement(MotionAxis axis, double distance, double feedRate) =>
        StartIncremental(SimulationMotionOwner.Jog, axis, distance, feedRate);

    /// <summary>
    /// Hold-to-jog using short planner-generated segments. Releasing the control lets the
    /// active segment reach its planned endpoint (zero velocity) before ownership is released.
    /// </summary>
    public ManualMotionCommandResult StartJogContinuous(MotionAxis axis, int direction,
        double feedRate, double segmentDistance = 0.1)
    {
        if (direction is not (-1 or 1) || !double.IsFinite(segmentDistance) ||
            segmentDistance <= 0 || segmentDistance > 1)
            return ManualMotionCommandResult.RejectedInvalidRequest;
        var result = StartIncremental(SimulationMotionOwner.Jog, axis,
            direction * segmentDistance, feedRate);
        if (result != ManualMotionCommandResult.Accepted)
            return result;
        lock (_sync)
        {
            _continuousJog = true;
            _continuousStopRequested = false;
            _continuousAxis = axis;
            _continuousDirection = direction;
            _continuousStep = segmentDistance;
            _continuousFeedRate = feedRate;
        }
        return result;
    }

    /// <summary>Release request: stop after the currently planned micro-segment reaches rest.</summary>
    public ManualMotionCommandResult RequestContinuousJogStop()
    {
        lock (_sync)
        {
            if (!_continuousJog || !_active || _owner != SimulationMotionOwner.Jog)
                return ManualMotionCommandResult.Idle;
            _continuousStopRequested = true;
            return ManualMotionCommandResult.Accepted;
        }
    }

    private bool PrepareNextContinuousSegment()
    {
        var target = _continuousAxis switch
        {
            MotionAxis.X => _position with { X = _position.X + _continuousDirection * _continuousStep },
            MotionAxis.Y => _position with { Y = _position.Y + _continuousDirection * _continuousStep },
            MotionAxis.Z => _position with { Z = _position.Z + _continuousDirection * _continuousStep },
            MotionAxis.A => _position with { A = (_position.A ?? 0) + _continuousDirection * _continuousStep },
            _ => _position
        };
        var machineAxis = _continuousAxis switch
        {
            MotionAxis.X => MachineAxis.X,
            MotionAxis.Y => MachineAxis.Y,
            MotionAxis.Z => MachineAxis.Z,
            MotionAxis.A => MachineAxis.A,
            _ => (MachineAxis)(-1)
        };
        if (!_coordinator.IsAxisEnabled(machineAxis) ||
            !_coordinator.IsPositionWithinConfiguredTravel(target))
        {
            _message = "Continuous Jog reached a configured machine travel boundary.";
            return false;
        }

        var lineText = $"G1 {_continuousAxis}{targetValue(_continuousAxis, target)} F{_continuousFeedRate}";
        var program = new ExternalGCodeProgram(
            "Simulated continuous Jog segment",
            new[] { new ExternalGCodeLine(1, lineText, 0, null, true) },
            new[] { new ExternalGCodeMove(1, ToolpathMoveKind.Cutting,
                _position, target, _continuousFeedRate, null, false, 1) },
            Array.Empty<ExternalGCodeIssue>(), Array.Empty<string>(), false);
        var plan = MotionPlanner.Plan(program, _plannerOptions);
        if (!plan.IsValid || plan.Blocks.Count != 1)
        {
            _message = string.Join("; ", plan.Issues.Select(issue => issue.Message));
            return false;
        }
        _samples = plan.Blocks.SelectMany(block => block.Samples).ToArray();
        _nextSampleIndex = _samples.Count > 1 ? 1 : 0;
        return true;
    }

    private void ClearContinuousJog()
    {
        _continuousJog = false;
        _continuousStopRequested = false;
        _continuousDirection = 0;
        _continuousStep = 0;
        _continuousFeedRate = 0;
    }

    /// <summary>Execute a validated one-command MDI result through the same planner and interlocks as Jog.</summary>
    public ManualMotionCommandResult StartMdiProgram(UnifiedGCodeResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (!result.IsValid || result.Program.Moves.Count == 0)
            return ManualMotionCommandResult.RejectedInvalidRequest;

        lock (_sync)
        {
            if (_active)
                return ManualMotionCommandResult.Busy;
            if (!_coordinator.MotionPermitted)
                return ManualMotionCommandResult.RejectedUnsafe;

            var first = result.Program.Moves[0].Start;
            if (!Near(first, _position))
            {
                _message = "MDI start position does not match the current simulated machine position.";
                return ManualMotionCommandResult.RejectedInvalidRequest;
            }

            foreach (var move in result.Program.Moves)
            {
                if (!WithinConfiguredAxes(move.Start) || !WithinConfiguredAxes(move.End))
                    return ManualMotionCommandResult.RejectedUnsafe;
            }

            var plan = MotionPlanner.Plan(result, _plannerOptions);
            if (!plan.IsValid || plan.Blocks.Count != result.Program.Moves.Count)
            {
                _message = string.Join("; ", plan.Issues.Select(issue => issue.Message));
                return ManualMotionCommandResult.RejectedPlanner;
            }

            var ownership = _coordinator.TryAcquireManualMotion(SimulationMotionOwner.Mdi);
            if (ownership != MotionOwnershipResult.Acquired)
            {
                _message = ownership.ToString();
                return ownership is MotionOwnershipResult.Busy or MotionOwnershipResult.AlreadyOwned
                    ? ManualMotionCommandResult.Busy : ManualMotionCommandResult.RejectedUnsafe;
            }

            _owner = SimulationMotionOwner.Mdi;
            _samples = plan.Blocks.SelectMany(block => block.Samples).ToArray();
            _nextSampleIndex = _samples.Count > 1 ? 1 : 0;
            _active = true;
            _message = "SIMULATION: MDI command planned and accepted.";
            return ManualMotionCommandResult.Accepted;
        }
    }

    private bool WithinConfiguredAxes(ToolpathPosition position)
    {
        foreach (var axis in new[] { MotionAxis.X, MotionAxis.Y, MotionAxis.Z, MotionAxis.A })
        {
            var value = axis switch
            {
                MotionAxis.X => position.X,
                MotionAxis.Y => position.Y,
                MotionAxis.Z => position.Z,
                MotionAxis.A => position.A ?? 0,
                _ => 0
            };
            var machineAxis = axis switch
            {
                MotionAxis.X => MachineAxis.X,
                MotionAxis.Y => MachineAxis.Y,
                MotionAxis.Z => MachineAxis.Z,
                MotionAxis.A => MachineAxis.A,
                _ => (MachineAxis)(-1)
            };
            if (axis == MotionAxis.A && !position.A.HasValue)
                continue;
            if (!_coordinator.IsAxisEnabled(machineAxis) ||
                !_coordinator.IsPositionWithinConfiguredTravel(position))
                return false;
            if (!double.IsFinite(value))
                return false;
        }
        return true;
    }

    private static bool Near(ToolpathPosition left, ToolpathPosition right) =>
        Math.Abs(left.X - right.X) <= 1e-6 &&
        Math.Abs(left.Y - right.Y) <= 1e-6 &&
        Math.Abs(left.Z - right.Z) <= 1e-6 &&
        Math.Abs((left.A ?? 0) - (right.A ?? 0)) <= 1e-6;

    public ManualMotionCommandResult StartMpgDetents(MotionAxis axis, int detents,
        double increment, double feedRate, bool deadmanEnabled)
    {
        if (!deadmanEnabled || detents == 0 || Math.Abs((long)detents) > 1000 ||
            !double.IsFinite(increment) || increment <= 0 ||
            !SupportedIncrement(axis, increment))
            return ManualMotionCommandResult.RejectedInvalidRequest;

        var distance = detents * increment;
        if (!double.IsFinite(distance) || distance == 0)
            return ManualMotionCommandResult.RejectedInvalidRequest;
        return StartIncremental(SimulationMotionOwner.Mpg, axis, distance, feedRate);
    }

    public ManualMotionCommandResult StartIncremental(SimulationMotionOwner owner,
        MotionAxis axis, double distance, double feedRate)
    {
        if (owner is not (SimulationMotionOwner.Jog or SimulationMotionOwner.Mpg) ||
            !Enum.IsDefined(axis) || !double.IsFinite(distance) || distance == 0 ||
            !double.IsFinite(feedRate) || feedRate <= 0)
            return ManualMotionCommandResult.RejectedInvalidRequest;

        lock (_sync)
        {
            if (_active)
                return ManualMotionCommandResult.Busy;
            if (!_coordinator.MotionPermitted)
                return ManualMotionCommandResult.RejectedUnsafe;

            var target = axis switch
            {
                MotionAxis.X => _position with { X = _position.X + distance },
                MotionAxis.Y => _position with { Y = _position.Y + distance },
                MotionAxis.Z => _position with { Z = _position.Z + distance },
                MotionAxis.A => _position with { A = (_position.A ?? 0) + distance },
                _ => _position
            };
            if (!Finite(target))
                return ManualMotionCommandResult.RejectedInvalidRequest;
            var machineAxis = axis switch
            {
                MotionAxis.X => MachineAxis.X,
                MotionAxis.Y => MachineAxis.Y,
                MotionAxis.Z => MachineAxis.Z,
                MotionAxis.A => MachineAxis.A,
                _ => (MachineAxis)(-1)
            };
            if (!_coordinator.IsAxisEnabled(machineAxis) || !_coordinator.IsPositionWithinConfiguredTravel(target))
                return ManualMotionCommandResult.RejectedUnsafe;

            var lineText = $"G1 {axis}{targetValue(axis, target)} F{feedRate}";
            var program = new ExternalGCodeProgram(
                $"Simulated {owner} move",
                new[] { new ExternalGCodeLine(1, lineText, 0, null, true) },
                new[] { new ExternalGCodeMove(1, ToolpathMoveKind.Cutting,
                    _position, target, feedRate, null, false, 1) },
                Array.Empty<ExternalGCodeIssue>(), Array.Empty<string>(), false);
            var plan = MotionPlanner.Plan(program, _plannerOptions);
            if (!plan.IsValid || plan.Blocks.Count != 1)
            {
                _message = string.Join("; ", plan.Issues.Select(issue => issue.Message));
                return ManualMotionCommandResult.RejectedPlanner;
            }

            var ownership = _coordinator.TryAcquireManualMotion(owner);
            if (ownership != MotionOwnershipResult.Acquired)
            {
                _message = ownership.ToString();
                return ownership is MotionOwnershipResult.Busy or MotionOwnershipResult.AlreadyOwned
                    ? ManualMotionCommandResult.Busy
                    : ManualMotionCommandResult.RejectedUnsafe;
            }

            _owner = owner;
            _samples = plan.Blocks.SelectMany(block => block.Samples).ToArray();
            _nextSampleIndex = _samples.Count > 1 ? 1 : 0;
            _active = true;
            _message = "SIMULATION: planned manual move accepted.";
            return ManualMotionCommandResult.Accepted;
        }
    }

    /// <summary>Disabling the simulated MPG deadman immediately terminates its current discrete move.</summary>
    public ManualMotionCommandResult DisableMpgDeadman()
    {
        lock (_sync)
        {
            if (!_active || _owner != SimulationMotionOwner.Mpg)
                return ManualMotionCommandResult.Idle;
            return Stop();
        }
    }

    /// <summary>Window or control focus loss immediately terminates the current simulated manual request.</summary>
    public ManualMotionCommandResult OnFocusLost() => Stop();

    /// <summary>Advance one planned sample. Ownership is released only after the endpoint is reached.</summary>
    public ManualMotionCommandResult Advance()
    {
        lock (_sync)
        {
            if (!_active)
                return ManualMotionCommandResult.Idle;
            _coordinator.RefreshSafety();
            if (!_coordinator.MotionPermitted)
            {
                _active = false;
                _owner = SimulationMotionOwner.None;
                _samples = Array.Empty<MotionPlanSample>();
                _nextSampleIndex = 0;
                ClearContinuousJog();
                _message = "Simulation interlock inhibited manual motion.";
                return ManualMotionCommandResult.RejectedUnsafe;
            }

            if (_nextSampleIndex < _samples.Count)
            {
                _position = _samples[_nextSampleIndex].Position;
                _nextSampleIndex++;
            }

            if (_nextSampleIndex >= _samples.Count)
            {
                var wasContinuous = _continuousJog || _continuousStopRequested;
                if (_continuousJog && !_continuousStopRequested)
                {
                    if (PrepareNextContinuousSegment())
                        return ManualMotionCommandResult.Accepted;
                    _continuousJog = false;
                }
                _active = false;
                _coordinator.ReleaseManualMotion(_owner);
                _owner = SimulationMotionOwner.None;
                ClearContinuousJog();
                _message ??= wasContinuous
                    ? "Continuous Jog stopped at a planned segment boundary."
                    : "SIMULATED manual move completed.";
                return wasContinuous ? ManualMotionCommandResult.Stopped : ManualMotionCommandResult.Completed;
            }

            return ManualMotionCommandResult.Accepted;
        }
    }

    /// <summary>Immediate non-resumable STOP for the current simulated manual action.</summary>
    public ManualMotionCommandResult Stop()
    {
        lock (_sync)
        {
            if (!_active)
                return ManualMotionCommandResult.Idle;
            _coordinator.ReleaseManualMotion(_owner);
            _active = false;
            _owner = SimulationMotionOwner.None;
            _samples = Array.Empty<MotionPlanSample>();
            _nextSampleIndex = 0;
            ClearContinuousJog();
            _message = "STOP: simulated manual action terminated; it cannot be resumed.";
            return ManualMotionCommandResult.Stopped;
        }
    }

    private static bool SupportedIncrement(MotionAxis axis, double increment)
    {
        var supported = axis == MotionAxis.A
            ? new[] { 0.001, 0.01, 0.1, 1d, 10d }
            : new[] { 0.001, 0.01, 0.1, 1d, 10d };
        return supported.Any(value => Math.Abs(value - increment) <= 1e-9);
    }

    private static bool Finite(ToolpathPosition position) =>
        double.IsFinite(position.X) && double.IsFinite(position.Y) &&
        double.IsFinite(position.Z) && (!position.A.HasValue || double.IsFinite(position.A.Value));

    private static string targetValue(MotionAxis axis, ToolpathPosition target) => axis switch
    {
        MotionAxis.X => target.X.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
        MotionAxis.Y => target.Y.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
        MotionAxis.Z => target.Z.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
        MotionAxis.A => (target.A ?? 0).ToString("R", System.Globalization.CultureInfo.InvariantCulture),
        _ => "0"
    };
}
