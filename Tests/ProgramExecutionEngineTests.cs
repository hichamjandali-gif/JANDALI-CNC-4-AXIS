using JandaliCnc4Axis.Core.Cam;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class ProgramExecutionEngineTests
{
    private static ExternalGCodeProgram Program(string code) =>
        UnifiedGCodeInterpreter.Interpret(code).Program;

    [Fact]
    public void CycleStartAdvancesCanonicalMovesAndCompletes()
    {
        var engine = new ProgramExecutionEngine();
        Assert.Equal(ProgramExecutionCommandResult.Accepted, engine.Load(Program("G0 X0\nG1 X10 F100\nG1 X20\nM30")));
        Assert.Equal(ProgramExecutionCommandResult.Accepted, engine.CycleStart());
        Assert.Equal(ProgramExecutionCommandResult.AlreadyInRequestedState, engine.CycleStart());

        while (engine.Snapshot.State == ProgramExecutionState.Running)
            engine.Advance();

        Assert.Equal(ProgramExecutionState.Completed, engine.Snapshot.State);
        Assert.Equal(20, engine.Snapshot.Position.X, 3);
        Assert.Equal(3, engine.Snapshot.CompletedMoveCount);
    }

    [Fact]
    public void FeedHoldPreservesExactCursorAndResumeContinuesWithoutReplay()
    {
        var engine = new ProgramExecutionEngine();
        engine.Load(Program("G0 X0\nG1 X10 F100\nG1 X20\nM30"));
        engine.CycleStart();
        engine.Advance();
        engine.Advance();
        var beforeHold = engine.Snapshot;

        Assert.Equal(ProgramExecutionCommandResult.Accepted, engine.FeedHold());
        Assert.Equal(ProgramExecutionState.HoldPending, engine.Snapshot.State);
        engine.Advance();
        Assert.Equal(ProgramExecutionState.Held, engine.Snapshot.State);
        Assert.Equal(beforeHold.NextMoveIndex, engine.Snapshot.NextMoveIndex);
        Assert.Equal(beforeHold.Position, engine.Snapshot.Position);

        Assert.Equal(ProgramExecutionCommandResult.Accepted, engine.Resume());
        engine.Advance();
        Assert.Equal(20, engine.Snapshot.Position.X, 3);
        Assert.Equal(3, engine.Snapshot.CompletedMoveCount);
    }

    [Fact]
    public void SingleBlockPausesOnlyAfterAllSegmentsFromOneSourceLine()
    {
        var engine = new ProgramExecutionEngine();
        var program = Program("G0 X10 Y0\nG2 X0 Y10 I-10 J0 F200\nG1 X20 F200\nM30");
        engine.Load(program, new ProgramExecutionOptions { SingleBlock = true });
        engine.CycleStart();

        engine.Advance();
        Assert.Equal(ProgramExecutionState.Held, engine.Snapshot.State);
        Assert.Equal(1, engine.Snapshot.CompletedMoveCount);
        engine.Resume();

        while (engine.Snapshot.State == ProgramExecutionState.Running)
            engine.Advance();

        Assert.Equal(ProgramExecutionState.Held, engine.Snapshot.State);
        Assert.Equal(program.Moves.Count(x => x.SourceLine == 2), engine.Snapshot.CompletedMoveCount - 1);
        Assert.Equal(program.Moves.Last(x => x.SourceLine == 2).End, engine.Snapshot.Position);
    }

    [Fact]
    public void StopIsNotResumableAndResetReturnsToInitialCursor()
    {
        var engine = new ProgramExecutionEngine();
        engine.Load(Program("G0 X0\nG1 X10 F100\nM30"));
        engine.CycleStart();
        engine.Advance();

        Assert.Equal(ProgramExecutionCommandResult.Accepted, engine.Stop());
        Assert.Equal(ProgramExecutionState.Stopped, engine.Snapshot.State);
        Assert.Equal(ProgramExecutionCommandResult.RejectedInvalidState, engine.Resume());
        Assert.Equal(ProgramExecutionCommandResult.Accepted, engine.Reset());
        Assert.Equal(ProgramExecutionState.Idle, engine.Snapshot.State);
        Assert.Equal(0, engine.Snapshot.NextMoveIndex);
    }

    [Fact]
    public void RejectsInvalidAndEmptyPrograms()
    {
        var engine = new ProgramExecutionEngine();
        Assert.Equal(ProgramExecutionCommandResult.RejectedInvalidProgram, engine.Load(Program("")));
        Assert.Equal(ProgramExecutionCommandResult.RejectedInvalidProgram,
            engine.Load(Program("G1 X10 F100\nG999\nM30")));
        Assert.Equal(ProgramExecutionCommandResult.RejectedInvalidProgram, engine.CycleStart());
    }

    [Fact]
    public void OptionsCannotChangeWhileRunning()
    {
        var engine = new ProgramExecutionEngine();
        engine.Load(Program("G0 X0\nG1 X10 F100\nM30"));
        engine.CycleStart();
        Assert.Equal(ProgramExecutionCommandResult.RejectedInvalidState,
            engine.SetOptions(new ProgramExecutionOptions { SingleBlock = true }));
    }

    [Fact]
    public void OptionalStopM1PausesOnlyWhenEnabled()
    {
        var program = Program("G0 X0\nM1\nG1 X10 F100\nM30");
        var disabled = new ProgramExecutionEngine();
        disabled.Load(program, new ProgramExecutionOptions { OptionalStopEnabled = false });
        disabled.CycleStart();
        while (disabled.Snapshot.State == ProgramExecutionState.Running)
            disabled.Advance();
        Assert.Equal(ProgramExecutionState.Completed, disabled.Snapshot.State);

        var enabled = new ProgramExecutionEngine();
        enabled.Load(program, new ProgramExecutionOptions { OptionalStopEnabled = true });
        enabled.CycleStart();
        enabled.Advance();
        Assert.Equal(ProgramExecutionState.Held, enabled.Snapshot.State);
        Assert.Equal(2, enabled.Snapshot.ActiveSourceLine);
        enabled.Resume();
        while (enabled.Snapshot.State == ProgramExecutionState.Running)
            enabled.Advance();
        Assert.Equal(ProgramExecutionState.Completed, enabled.Snapshot.State);
        Assert.Equal(10, enabled.Snapshot.Position.X, 3);
    }

    [Fact]
    public void MandatoryM0AlwaysPausesAtItsSourceBoundary()
    {
        var engine = new ProgramExecutionEngine();
        engine.Load(Program("G0 X0\nM0\nG1 X10 F100\nM30"));
        engine.CycleStart();
        engine.Advance();
        Assert.Equal(ProgramExecutionState.Held, engine.Snapshot.State);
        Assert.Equal(2, engine.Snapshot.ActiveSourceLine);
        engine.Resume();
        while (engine.Snapshot.State == ProgramExecutionState.Running)
            engine.Advance();
        Assert.Equal(ProgramExecutionState.Completed, engine.Snapshot.State);
    }


    [Fact]
    public void SingleBlockStepsModalOnlyBlocksIndividually()
    {
        var engine = new ProgramExecutionEngine();
        engine.Load(Program("G21\nG90\nG0 X0\nG1 X10 F100\nM30"),
            new ProgramExecutionOptions { SingleBlock = true });
        engine.CycleStart();

        engine.Advance();
        Assert.Equal(ProgramExecutionState.Held, engine.Snapshot.State);
        Assert.Equal(1, engine.Snapshot.ActiveSourceLine);
        engine.Resume();
        engine.Advance();
        Assert.Equal(ProgramExecutionState.Held, engine.Snapshot.State);
        Assert.Equal(2, engine.Snapshot.ActiveSourceLine);
    }


    [Fact]
    public void M1OnMotionBlockPausesAfterThatBlockExecutes()
    {
        var engine = new ProgramExecutionEngine();
        engine.Load(Program("G1 X10 F100 M1\nG1 X20 F100\nM30"),
            new ProgramExecutionOptions { OptionalStopEnabled = true });
        engine.CycleStart();
        engine.Advance();
        Assert.Equal(ProgramExecutionState.Held, engine.Snapshot.State);
        Assert.Equal(10, engine.Snapshot.Position.X, 3);
        Assert.Equal(1, engine.Snapshot.ActiveSourceLine);
    }

    [Fact]
    public void TrailingM1PausesBeforeProgramCompletion()
    {
        var engine = new ProgramExecutionEngine();
        engine.Load(Program("G0 X0\nG1 X10 F100\nM1\nM30"),
            new ProgramExecutionOptions { OptionalStopEnabled = true });
        engine.CycleStart();
        engine.Advance();
        engine.Advance();
        Assert.Equal(ProgramExecutionState.Held, engine.Snapshot.State);
        Assert.Equal(3, engine.Snapshot.ActiveSourceLine);
        engine.Resume();
        engine.Advance();
        Assert.Equal(ProgramExecutionState.Completed, engine.Snapshot.State);
    }


    [Fact]
    public void CompletedSourceLinesIncludesModalAndMotionBlocks()
    {
        var engine = new ProgramExecutionEngine();
        engine.Load(Program("G21\nG90\nG0 X0\nG1 X10 F100\nM30"));
        engine.CycleStart();
        engine.Advance();
        Assert.Contains(1, engine.CompletedSourceLines);
        Assert.Contains(2, engine.CompletedSourceLines);
        Assert.Contains(3, engine.CompletedSourceLines);
        engine.Advance();
        Assert.Equal(ProgramExecutionState.Completed, engine.Snapshot.State);
        Assert.Contains(4, engine.CompletedSourceLines);
        Assert.Contains(5, engine.CompletedSourceLines);
    }

}
