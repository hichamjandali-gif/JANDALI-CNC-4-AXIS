using System.Globalization;
using System.Text.RegularExpressions;
using JandaliCnc4Axis.Core.Cam;

namespace JandaliCnc4Axis.Core.Machine;

public enum MdiCommandStatus
{
    Accepted, CompletedModalOnly, RejectedSyntax, RejectedUnsupported,
    RejectedInterpreter, RejectedPlanner, Busy, RejectedUnsafe
}

public sealed record MdiCommandResult(
    MdiCommandStatus Status, string Command,
    IReadOnlyList<ExternalGCodeIssue> Diagnostics,
    ToolpathPosition MachinePosition, GCodeModalSnapshot ModalState, string Message);

/// <summary>
/// Transactional, single-block MDI session. Modal state commits only after interpretation
/// and (for motion) planner/ownership acceptance. The initial dialect is deliberately narrow.
/// </summary>
public sealed class MdiSession
{
    private static readonly Regex Word = new(@"([A-Z])([+-]?(?:\d+(?:\.\d*)?|\.\d+))",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private readonly MachineSimulationCoordinator _coordinator;
    private readonly ManualMotionEngine _motion;
    private readonly UnifiedGCodeOptions _baseInterpreterOptions;
    private GCodeModalSnapshot _modal;
    private ToolpathPosition _workPosition;
    private string? _lastMessage;

    public MdiSession(MachineSimulationCoordinator coordinator, ManualMotionEngine motion,
        MotionPlannerOptions plannerOptions, UnifiedGCodeOptions interpreterOptions,
        ToolpathPosition initialPosition)
    {
        _coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
        _motion = motion ?? throw new ArgumentNullException(nameof(motion));
        ArgumentNullException.ThrowIfNull(plannerOptions);
        _baseInterpreterOptions = interpreterOptions ?? throw new ArgumentNullException(nameof(interpreterOptions));
        if (!Finite(initialPosition))
            throw new ArgumentException("Initial MDI position must be finite.", nameof(initialPosition));
        _workPosition = initialPosition;
        _modal = new GCodeModalSnapshot(false, true, false, 17, 0, 54, 40,
            false, 0, 0, 94, 0, null, null, null, null, true,
            new GCodeOffset(), new GCodeOffset(), null, false, 64, 0);
        SynchronizePosition(initialPosition);
    }

    public GCodeModalSnapshot ModalState => _modal;
    public ToolpathPosition MachinePosition => _motion.Snapshot.Position;
    public string? LastMessage => _lastMessage;
    public bool IsBusy => _motion.Snapshot.Active && _motion.Snapshot.Owner == SimulationMotionOwner.Mdi;

    public void SynchronizePosition(ToolpathPosition machinePosition)
    {
        if (IsBusy || !Finite(machinePosition)) return;
        var work = _baseInterpreterOptions.WorkOffsets.TryGetValue(_modal.WorkSystem, out var offset)
            ? offset : new GCodeOffset();
        var toolLength = _modal.ToolLengthEnabled ? _modal.ToolLength : 0;
        _workPosition = new ToolpathPosition(
            machinePosition.X - work.X - _modal.LocalOffset.X - _modal.G92Offset.X,
            machinePosition.Y - work.Y - _modal.LocalOffset.Y - _modal.G92Offset.Y,
            machinePosition.Z - work.Z - _modal.LocalOffset.Z - _modal.G92Offset.Z - toolLength,
            machinePosition.A);
    }

    public MdiCommandResult Submit(string? command)
    {
        var text = (command ?? string.Empty).Trim();
        if (text.Length == 0 || text.Length > 256 || text.Contains('\n') || text.Contains('\r'))
            return Reject(MdiCommandStatus.RejectedSyntax, text, "Enter exactly one non-empty G-code block (maximum 256 characters).");
        if (!ValidateAllowlist(text, out var allowMessage))
            return Reject(MdiCommandStatus.RejectedUnsupported, text, allowMessage);
        if (_motion.Snapshot.Active ||
            _coordinator.Ownership.Owner != SimulationMotionOwner.None)
            return Reject(MdiCommandStatus.Busy, text, "Another motion owner is active; wait until the shared motion pipeline is idle.");
        if (!_coordinator.MotionPermitted)
            return Reject(MdiCommandStatus.RejectedUnsafe, text, "Machine simulation interlock is active.");

        var options = _baseInterpreterOptions with
        {
            InitialModalState = _modal,
            InitialMachinePosition = _motion.Snapshot.Position,
            InitialWorkPosition = _workPosition,
            AllowModalOnlyProgram = true
        };

        UnifiedGCodeResult interpreted;
        try { interpreted = UnifiedGCodeInterpreter.Interpret(text, "MDI", options); }
        catch (ArgumentException ex)
        { return Reject(MdiCommandStatus.RejectedInterpreter, text, ex.Message); }

        if (!interpreted.IsValid || interpreted.ModalStates.Count == 0)
            return new MdiCommandResult(MdiCommandStatus.RejectedInterpreter, text,
                interpreted.Program.Errors, _motion.Snapshot.Position, _modal,
                string.Join("; ", interpreted.Program.Errors.Select(issue => issue.Message)));

        var nextModal = interpreted.ModalStates[^1];
        if (interpreted.Program.Moves.Count > 0)
        {
            var motionResult = _motion.StartMdiProgram(interpreted);
            if (motionResult != ManualMotionCommandResult.Accepted)
            {
                var status = motionResult switch
                {
                    ManualMotionCommandResult.Busy => MdiCommandStatus.Busy,
                    ManualMotionCommandResult.RejectedPlanner => MdiCommandStatus.RejectedPlanner,
                    _ => MdiCommandStatus.RejectedUnsafe
                };
                return Reject(status, text, _motion.Snapshot.Message ?? motionResult.ToString());
            }
        }

        _modal = nextModal;
        _workPosition = interpreted.FinalWorkPosition;
        _lastMessage = interpreted.Program.Moves.Count == 0
            ? "MDI modal state updated; no motion requested."
            : "MDI command accepted by the planner; simulation is advancing.";
        var statusResult = interpreted.Program.Moves.Count == 0
            ? MdiCommandStatus.CompletedModalOnly : MdiCommandStatus.Accepted;
        return new MdiCommandResult(statusResult, text, Array.Empty<ExternalGCodeIssue>(),
            _motion.Snapshot.Position, _modal, _lastMessage);
    }

    public ManualMotionCommandResult Advance()
    {
        var result = _motion.Advance();
        if (result == ManualMotionCommandResult.Completed)
            _lastMessage = "MDI block completed in simulation.";
        else if (result == ManualMotionCommandResult.RejectedUnsafe)
        {
            SynchronizePosition(_motion.Snapshot.Position);
            _lastMessage = "MDI motion stopped by a simulation interlock.";
        }
        return result;
    }

    public ManualMotionCommandResult Stop()
    {
        var result = _motion.Stop();
        if (result == ManualMotionCommandResult.Stopped)
        {
            SynchronizePosition(_motion.Snapshot.Position);
            _lastMessage = "MDI STOP: current block terminated and cannot be resumed.";
        }
        return result;
    }

    private MdiCommandResult Reject(MdiCommandStatus status, string command, string message)
    {
        _lastMessage = message;
        return new MdiCommandResult(status, command, Array.Empty<ExternalGCodeIssue>(),
            _motion.Snapshot.Position, _modal, message);
    }

    private static bool ValidateAllowlist(string command, out string message)
    {
        message = string.Empty;
        var matches = Word.Matches(command);
        var residue = Word.Replace(command, string.Empty).Replace(" ", string.Empty).Replace("\t", string.Empty);
        if (matches.Count == 0 || residue.Length != 0)
        {
            message = "Only one simple G-code block is accepted; unsupported text is rejected.";
            return false;
        }
        foreach (Match match in matches)
        {
            var letter = char.ToUpperInvariant(match.Groups[1].Value[0]);
            if (letter is not ('G' or 'X' or 'Y' or 'Z' or 'A' or 'F'))
            {
                message = $"MDI word {letter} is not in the safe MDI allowlist.";
                return false;
            }
            if (letter != 'G') continue;
            if (!double.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var g))
            {
                message = "Invalid G-code number.";
                return false;
            }
            var allowed = new[] { 0d, 1d, 17d, 18d, 19d, 20d, 21d, 54d, 55d, 56d, 57d, 58d, 59d, 61d, 64d, 90d, 91d, 90.1d, 91.1d };
            if (!allowed.Any(value => Math.Abs(value - g) < 1e-8))
            {
                message = $"G{g.ToString(CultureInfo.InvariantCulture)} is not enabled in the conservative MDI allowlist.";
                return false;
            }
        }
        return true;
    }

    private static bool Finite(ToolpathPosition p) =>
        double.IsFinite(p.X) && double.IsFinite(p.Y) && double.IsFinite(p.Z) &&
        (!p.A.HasValue || double.IsFinite(p.A.Value));
}
