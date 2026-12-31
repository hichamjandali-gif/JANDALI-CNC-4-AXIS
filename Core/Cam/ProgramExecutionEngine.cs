namespace JandaliCnc4Axis.Core.Cam;

public enum ProgramExecutionState
{
    Idle, Running, HoldPending, Held, Stopping, Stopped, Completed, Faulted
}

public enum ProgramExecutionCommandResult
{
    Accepted, AlreadyInRequestedState, RejectedInvalidState, RejectedInvalidProgram
}

public sealed record ProgramExecutionOptions
{
    public bool SingleBlock { get; init; }
    public bool OptionalStopEnabled { get; init; }
}

public sealed record ProgramExecutionSnapshot(
    ProgramExecutionState State,
    int NextMoveIndex,
    int? ActiveSourceLine,
    int CompletedMoveCount,
    ToolpathPosition Position,
    bool SingleBlock,
    bool OptionalStopEnabled,
    string? Message);

/// <summary>
/// Deterministic simulation-only executor for canonical moves emitted by UnifiedGCodeInterpreter.
/// One call to Advance performs one canonical segment. It has no controller or hardware dependency.
/// </summary>
public sealed class ProgramExecutionEngine
{
    private ExternalGCodeProgram? _program;
    private ProgramExecutionOptions _options = new();
    private ProgramExecutionState _state = ProgramExecutionState.Idle;
    private int _nextMove;
    private int? _activeLine;
    private int _completedMoves;
    private ToolpathPosition _position = new(0, 0, 0);
    private string? _message;
    private readonly HashSet<int> _completedLines = new();
    private readonly HashSet<int> _processedStopLines = new();
    private int _lastProcessedSourceLine;

    public ProgramExecutionSnapshot Snapshot => new(
        _state, _nextMove, _activeLine, _completedMoves, _position,
        _options.SingleBlock, _options.OptionalStopEnabled, _message);

    public IReadOnlySet<int> CompletedSourceLines => _completedLines;

    public ProgramExecutionCommandResult Load(ExternalGCodeProgram program, ProgramExecutionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (!program.IsValid || program.Moves.Count == 0)
            return ProgramExecutionCommandResult.RejectedInvalidProgram;

        _program = program;
        _options = options ?? new ProgramExecutionOptions();
        _state = ProgramExecutionState.Idle;
        _nextMove = 0;
        _activeLine = null;
        _completedMoves = 0;
        _position = program.Moves[0].Start;
        _message = null;
        _completedLines.Clear();
        _processedStopLines.Clear();
        _lastProcessedSourceLine = 0;
        return ProgramExecutionCommandResult.Accepted;
    }

    public ProgramExecutionCommandResult SetOptions(ProgramExecutionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (_state is ProgramExecutionState.Running or ProgramExecutionState.HoldPending or ProgramExecutionState.Stopping)
            return ProgramExecutionCommandResult.RejectedInvalidState;
        _options = options;
        return ProgramExecutionCommandResult.Accepted;
    }

    public ProgramExecutionCommandResult CycleStart()
    {
        if (_program is null || !_program.IsValid)
            return ProgramExecutionCommandResult.RejectedInvalidProgram;
        if (_state == ProgramExecutionState.Running)
            return ProgramExecutionCommandResult.AlreadyInRequestedState;
        if (_state != ProgramExecutionState.Idle)
            return ProgramExecutionCommandResult.RejectedInvalidState;
        if (_activeLine.HasValue) _completedLines.Add(_activeLine.Value);
        _state = ProgramExecutionState.Running;
        _message = null;
        return ProgramExecutionCommandResult.Accepted;
    }

    public ProgramExecutionCommandResult FeedHold()
    {
        if (_state == ProgramExecutionState.Held || _state == ProgramExecutionState.HoldPending)
            return ProgramExecutionCommandResult.AlreadyInRequestedState;
        if (_state != ProgramExecutionState.Running)
            return ProgramExecutionCommandResult.RejectedInvalidState;
        _state = ProgramExecutionState.HoldPending;
        _message = "Feed hold requested; applied at the next simulation update boundary.";
        return ProgramExecutionCommandResult.Accepted;
    }

    public ProgramExecutionCommandResult Resume()
    {
        if (_state != ProgramExecutionState.Held)
            return ProgramExecutionCommandResult.RejectedInvalidState;
        _state = ProgramExecutionState.Running;
        _message = null;
        return ProgramExecutionCommandResult.Accepted;
    }

    public ProgramExecutionCommandResult Stop()
    {
        if (_state is ProgramExecutionState.Idle or ProgramExecutionState.Stopped)
            return ProgramExecutionCommandResult.AlreadyInRequestedState;
        if (_state is ProgramExecutionState.Completed or ProgramExecutionState.Faulted)
            return ProgramExecutionCommandResult.RejectedInvalidState;
        _state = ProgramExecutionState.Stopping;
        _message = "Simulation stop requested.";
        _state = ProgramExecutionState.Stopped;
        return ProgramExecutionCommandResult.Accepted;
    }

    public ProgramExecutionCommandResult Reset()
    {
        if (_program is null)
            return ProgramExecutionCommandResult.RejectedInvalidProgram;
        if (_state is ProgramExecutionState.Running or ProgramExecutionState.HoldPending or ProgramExecutionState.Stopping)
            return ProgramExecutionCommandResult.RejectedInvalidState;
        _nextMove = 0;
        _activeLine = null;
        _completedMoves = 0;
        _position = _program.Moves[0].Start;
        _completedLines.Clear();
        _processedStopLines.Clear();
        _lastProcessedSourceLine = 0;
        _state = ProgramExecutionState.Idle;
        _message = null;
        return ProgramExecutionCommandResult.Accepted;
    }

    /// <summary>Advances exactly one canonical segment at a deterministic simulation boundary.</summary>
    public ProgramExecutionSnapshot Advance()
    {
        if (_state == ProgramExecutionState.HoldPending)
        {
            _state = ProgramExecutionState.Held;
            return Snapshot;
        }
        if (_state != ProgramExecutionState.Running || _program is null)
            return Snapshot;

        if (_nextMove >= _program.Moves.Count)
        {
            var trailingBlock = _program.Lines.FirstOrDefault(line =>
                line.IsExecutableBlock && line.LineNumber > _lastProcessedSourceLine &&
                (_options.SingleBlock || line.ProgramStopCode == 0 ||
                 (line.ProgramStopCode == 1 && _options.OptionalStopEnabled)));
            if (trailingBlock is not null)
            {
                _lastProcessedSourceLine = trailingBlock.LineNumber;
                _activeLine = trailingBlock.LineNumber;
                _completedLines.Add(trailingBlock.LineNumber);
                _state = ProgramExecutionState.Held;
                _message = trailingBlock.ProgramStopCode == 0 ? "M0 program stop reached." :
                    trailingBlock.ProgramStopCode == 1 ? "M1 optional stop reached." :
                    "Single Block completed one non-motion source block.";
                return Snapshot;
            }
            foreach (var trailing in _program.Lines.Where(line =>
                line.IsExecutableBlock && line.LineNumber > _lastProcessedSourceLine))
            {
                _completedLines.Add(trailing.LineNumber);
                _lastProcessedSourceLine = trailing.LineNumber;
            }
            _state = ProgramExecutionState.Completed;
            _activeLine = null;
            return Snapshot;
        }

        var nextMove = _program.Moves[_nextMove];
        var pendingSourceBlock = _options.SingleBlock
            ? _program.Lines.FirstOrDefault(line => line.IsExecutableBlock &&
                line.MoveIndex is null && line.LineNumber > _lastProcessedSourceLine &&
                line.LineNumber < nextMove.SourceLine)
            : null;
        if (pendingSourceBlock is not null)
        {
            _lastProcessedSourceLine = pendingSourceBlock.LineNumber;
            _activeLine = pendingSourceBlock.LineNumber;
            _completedLines.Add(pendingSourceBlock.LineNumber);
            _state = ProgramExecutionState.Held;
            _message = "Single Block completed one non-motion source block.";
            return Snapshot;
        }
        var stopLine = _program.Lines.FirstOrDefault(line =>
            line.ProgramStopCode.HasValue &&
            line.LineNumber > _lastProcessedSourceLine &&
            line.LineNumber < nextMove.SourceLine &&
            !_processedStopLines.Contains(line.LineNumber) &&
            (line.ProgramStopCode == 0 || _options.OptionalStopEnabled));
        if (stopLine is not null)
        {
            _processedStopLines.Add(stopLine.LineNumber);
            _lastProcessedSourceLine = stopLine.LineNumber;
            _activeLine = stopLine.LineNumber;
            _state = ProgramExecutionState.Held;
            _message = stopLine.ProgramStopCode == 0
                ? "M0 program stop reached."
                : "M1 optional stop reached.";
            return Snapshot;
        }

        if (!_options.SingleBlock)
        {
            foreach (var modalBlock in _program.Lines.Where(line =>
                line.IsExecutableBlock && line.MoveIndex is null &&
                line.LineNumber > _lastProcessedSourceLine &&
                line.LineNumber < nextMove.SourceLine))
            {
                _completedLines.Add(modalBlock.LineNumber);
                _lastProcessedSourceLine = modalBlock.LineNumber;
            }
        }

        var move = nextMove;
        if (_activeLine.HasValue && _activeLine.Value != move.SourceLine)
            _completedLines.Add(_activeLine.Value);
        _activeLine = move.SourceLine;
        _lastProcessedSourceLine = move.SourceLine;
        _position = move.End;
        _nextMove++;
        _completedMoves++;

        var sourceBlockEnded = _nextMove >= _program.Moves.Count ||
            _program.Moves[_nextMove].SourceLine != move.SourceLine;
        if (sourceBlockEnded)
        {
            _completedLines.Add(move.SourceLine);
            var stopOnCompletedBlock = _program.Lines.FirstOrDefault(line =>
                line.LineNumber == move.SourceLine && line.ProgramStopCode.HasValue &&
                (line.ProgramStopCode == 0 || _options.OptionalStopEnabled));
            var followingStop = stopOnCompletedBlock ?? _program.Lines.FirstOrDefault(line =>
                line.ProgramStopCode.HasValue &&
                line.LineNumber > move.SourceLine &&
                !_processedStopLines.Contains(line.LineNumber) &&
                (_nextMove >= _program.Moves.Count ||
                 line.LineNumber < _program.Moves[_nextMove].SourceLine) &&
                (line.ProgramStopCode == 0 || _options.OptionalStopEnabled));

            if (followingStop is not null)
            {
                _processedStopLines.Add(followingStop.LineNumber);
                _lastProcessedSourceLine = Math.Max(_lastProcessedSourceLine, followingStop.LineNumber);
                _activeLine = followingStop.LineNumber;
                _state = ProgramExecutionState.Held;
                _message = followingStop.ProgramStopCode == 0
                    ? "M0 program stop reached."
                    : "M1 optional stop reached.";
            }
            else if (_options.SingleBlock)
            {
                _completedLines.Add(move.SourceLine);
                _state = ProgramExecutionState.Held;
                _message = "Single Block completed one source motion block.";
            }
            else if (_nextMove >= _program.Moves.Count)
            {
                _completedLines.Add(move.SourceLine);
                var pendingTrailingBlock = _program.Lines.Any(line =>
                    line.IsExecutableBlock && line.LineNumber > move.SourceLine &&
                    (line.ProgramStopCode == 0 ||
                     (line.ProgramStopCode == 1 && _options.OptionalStopEnabled)));
                if (pendingTrailingBlock)
                    _state = ProgramExecutionState.Running;
                else
                {
                    foreach (var trailing in _program.Lines.Where(line =>
                        line.IsExecutableBlock && line.LineNumber > _lastProcessedSourceLine))
                    {
                        _completedLines.Add(trailing.LineNumber);
                        _lastProcessedSourceLine = trailing.LineNumber;
                    }
                    _activeLine = null;
                    _state = ProgramExecutionState.Completed;
                }
            }
        }
        return Snapshot;
    }
}
