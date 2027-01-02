using JandaliCnc4Axis.Core.Cam;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class CamExecutionAdapterTests
{
    private static GeneratedOperationToolpath Path(params ToolpathMove[] moves) =>
        new(Guid.Parse("11111111-1111-1111-1111-111111111111"), "Contour A", moves);

    [Fact]
    public void ConvertsLinearMovesToCanonicalProgramAndPreservesOperationProvenance()
    {
        var path = Path(
            new ToolpathMove(ToolpathMoveKind.Rapid, new ToolpathPosition(10, 0, 5), 500),
            new ToolpathMove(ToolpathMoveKind.Cutting, new ToolpathPosition(20, 0, 0), 120));

        var result = CamExecutionAdapter.Convert(new[] { path }, new ToolpathPosition(0, 0, 5),
            new CamExecutionAdapterOptions { RapidRateMmPerMinute = 2400 });

        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        var execution = Assert.IsType<CamExecutionProgram>(result.ExecutionProgram);
        Assert.True(execution.Program.IsValid);
        Assert.Equal(2, execution.Program.Moves.Count);
        Assert.Equal(ToolpathMoveKind.Rapid, execution.Program.Moves[0].Kind);
        Assert.Equal(2400, execution.Program.Moves[0].FeedRate);
        Assert.Equal(0, execution.Program.Moves[0].MotionCode);
        Assert.Equal(ToolpathMoveKind.Cutting, execution.Program.Moves[1].Kind);
        Assert.Equal(120, execution.Program.Moves[1].FeedRate);
        Assert.Equal(1, execution.Program.Moves[1].MotionCode);
        Assert.Equal(path.OperationId, execution.Sources[1].OperationId);
        Assert.Equal("Contour A", execution.Sources[1].OperationName);
        Assert.Equal(1, execution.Sources[1].OriginalMoveIndex);
        Assert.Equal(2, execution.Program.Moves[1].SourceLine);
    }

    [Fact]
    public void RequiresExplicitFiniteInitialPositionAndNeverAssumesMachineStart()
    {
        var path = Path(new ToolpathMove(ToolpathMoveKind.Rapid,
            new ToolpathPosition(10, 0, 5), 300));
        Assert.False(CamExecutionAdapter.Convert(new[] { path }, null).IsValid);
        Assert.False(CamExecutionAdapter.Convert(new[] { path },
            new ToolpathPosition(double.NaN, 0, 0)).IsValid);
    }

    [Fact]
    public void TessellatesArcDeterministicallyAndKeepsAllChordsInOneSourceBlock()
    {
        var path = Path(new ToolpathMove(ToolpathMoveKind.Cutting,
            new ToolpathPosition(0, 10, 0), 100,
            new ToolpathPosition(0, 0, 0), ArcClockwise: false));
        var options = new CamExecutionAdapterOptions { ArcChordToleranceMm = 0.02 };

        var first = CamExecutionAdapter.Convert(new[] { path }, new ToolpathPosition(10, 0, 0), options);
        var second = CamExecutionAdapter.Convert(new[] { path }, new ToolpathPosition(10, 0, 0), options);

        Assert.True(first.IsValid, string.Join("; ", first.Errors));
        Assert.True(second.IsValid, string.Join("; ", second.Errors));
        var a = Assert.IsType<CamExecutionProgram>(first.ExecutionProgram);
        var b = Assert.IsType<CamExecutionProgram>(second.ExecutionProgram);
        Assert.True(a.Program.Moves.Count > 1);
        Assert.Equal(a.Program.Moves, b.Program.Moves);
        Assert.All(a.Program.Moves, move => Assert.Equal(1, move.SourceLine));
        Assert.All(a.Sources, source => Assert.Equal(0, source.OriginalMoveIndex));
        Assert.Equal(new ToolpathPosition(0, 10, 0), a.Program.Moves[^1].End);
        Assert.Equal(a.Program.Moves.Count, a.Sources.Count);
        Assert.Single(a.Program.Lines);
    }

    [Fact]
    public void RejectsInconsistentArcRadiusAndSegmentCapOverflow()
    {
        var invalidArc = Path(new ToolpathMove(ToolpathMoveKind.Cutting,
            new ToolpathPosition(0, 11, 0), 100,
            new ToolpathPosition(0, 0, 0), ArcClockwise: false));
        Assert.False(CamExecutionAdapter.Convert(new[] { invalidArc },
            new ToolpathPosition(10, 0, 0),
            new CamExecutionAdapterOptions { ArcRadiusToleranceMm = 0.01 }).IsValid);

        var validArc = Path(new ToolpathMove(ToolpathMoveKind.Cutting,
            new ToolpathPosition(0, 10, 0), 100,
            new ToolpathPosition(0, 0, 0), ArcClockwise: false));
        Assert.False(CamExecutionAdapter.Convert(new[] { validArc },
            new ToolpathPosition(10, 0, 0),
            new CamExecutionAdapterOptions
            {
                ArcChordToleranceMm = 1e-8,
                MaximumSegmentsPerArc = 2
            }).IsValid);
    }

    [Fact]
    public void RejectsInvalidFeedAndInvalidAdapterLimits()
    {
        var path = Path(new ToolpathMove(ToolpathMoveKind.Cutting,
            new ToolpathPosition(10, 0, 0), double.NaN));
        Assert.False(CamExecutionAdapter.Convert(new[] { path },
            new ToolpathPosition(0, 0, 0)).IsValid);
        var valid = Path(new ToolpathMove(ToolpathMoveKind.Rapid,
            new ToolpathPosition(10, 0, 0), 100));
        Assert.False(CamExecutionAdapter.Convert(new[] { valid },
            new ToolpathPosition(0, 0, 0),
            new CamExecutionAdapterOptions { RapidRateMmPerMinute = 0 }).IsValid);
    }

    [Fact]
    public void PreservesExplicitRotaryCoordinatesWithoutInferringMissingAValues()
    {
        var path = Path(new ToolpathMove(ToolpathMoveKind.Cutting,
            new ToolpathPosition(10, 0, 0, 45), 100));
        var result = CamExecutionAdapter.Convert(new[] { path }, new ToolpathPosition(0, 0, 0, 45));
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        var move = Assert.Single(Assert.IsType<CamExecutionProgram>(result.ExecutionProgram).Program.Moves);
        Assert.Equal(45, move.End.A);
        Assert.Equal(45, move.Start.A);
    }

    [Fact]
    public void EnforcesCanonicalMoveCapAcrossAllOperations()
    {
        var first = Path(new ToolpathMove(ToolpathMoveKind.Rapid, new ToolpathPosition(1, 0, 0), 100));
        var second = new GeneratedOperationToolpath(Guid.NewGuid(), "Second",
            new[] { new ToolpathMove(ToolpathMoveKind.Rapid, new ToolpathPosition(2, 0, 0), 100) });
        var result = CamExecutionAdapter.Convert(new[] { first, second },
            new ToolpathPosition(0, 0, 0),
            new CamExecutionAdapterOptions { MaximumCanonicalMoves = 1 });
        Assert.False(result.IsValid);
    }
    [Fact]
    public void PreservesControlledRetractAsFeedMotionRatherThanRapid()
    {
        var path = Path(
            new ToolpathMove(ToolpathMoveKind.Retract, new ToolpathPosition(10, 0, 5), 80));
        var result = CamExecutionAdapter.Convert(new[] { path }, new ToolpathPosition(10, 0, 0));
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        var move = Assert.Single(Assert.IsType<CamExecutionProgram>(result.ExecutionProgram).Program.Moves);
        Assert.Equal(ToolpathMoveKind.Retract, move.Kind);
        Assert.Equal(80, move.FeedRate);
        Assert.Equal(1, move.MotionCode);
    }

    [Fact]
    public void ConvertsInchProjectCoordinatesAndFeedsToPlannerMillimeters()
    {
        var path = Path(new ToolpathMove(ToolpathMoveKind.Cutting,
            new ToolpathPosition(1, 0, 0), 100));
        var result = CamExecutionAdapter.Convert(new[] { path }, new ToolpathPosition(0, 0, 0),
            new CamExecutionAdapterOptions { InputUnits = "inch" });
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        var move = Assert.Single(Assert.IsType<CamExecutionProgram>(result.ExecutionProgram).Program.Moves);
        Assert.Equal(25.4, move.End.X, 8);
        Assert.Equal(2540, move.FeedRate, 8);
    }

    [Fact]
    public void RejectsArcCenterWithContradictoryRotaryMetadata()
    {
        var path = Path(new ToolpathMove(ToolpathMoveKind.Cutting,
            new ToolpathPosition(0, 10, 0, 45), 100,
            new ToolpathPosition(0, 0, 0, 90), ArcClockwise: false));
        var result = CamExecutionAdapter.Convert(new[] { path },
            new ToolpathPosition(10, 0, 0, 45));
        Assert.False(result.IsValid);
    }

}
