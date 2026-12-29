using JandaliCnc4Axis.Core.Cam;
using JandaliCnc4Axis.Core.Projects;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class ToolpathSweptVolumeBuilderTests
{
    private static (ProjectDocument Project, ProjectOperation Operation) Fixture()
    {
        var tool = new ProjectTool { Name = "6 mm end mill", Type = "EndMill", Diameter = 6,
            CuttingLength = 12, Flutes = 2, FeedRate = 100, PlungeRate = 50,
            SpindleSpeedRpm = 1000, MaxStepDown = 2, MaxStepOver = 3 };
        var operation = new ProjectOperation { Name = "Sweep", Type = "Profile", ToolId = tool.Id,
            Enabled = true, Order = 1, Depth = 2, StepDown = 1, StepOver = 2 };
        return (new ProjectDocument
        {
            Stock = new ProjectStock { Material = "Aluminum", Length = 100, Width = 80, Height = 20 },
            Cam = new CamSetup { WorkOriginX = 0, WorkOriginY = 0, WorkOriginZ = 0,
                ClearanceHeight = 5, SafeHeight = 10 },
            Tools = new() { tool }, Operations = new() { operation }
        }, operation);
    }

    private static ToolpathSimulationOptions Options(double step = 1) => new()
    {
        RapidRate = 1000, MaximumInterpolationStep = step,
        XLimits = new SimulationAxisLimits(0, 100),
        YLimits = new SimulationAxisLimits(0, 80),
        ZLimits = new SimulationAxisLimits(-20, 20),
        ALimits = new SimulationAxisLimits(-180, 180),
        HolderDiameter = 12, HolderLength = 20, ToolStickout = 12
    };

    [Fact]
    public void LinearMoveProducesConnectedSweptIntervalsAndPreservesMoveKind()
    {
        var (project, operation) = Fixture();
        var path = new GeneratedOperationToolpath(operation.Id, operation.Name, new[]
        {
            new ToolpathMove(ToolpathMoveKind.Rapid, new(20, 20, 5), 1000),
            new ToolpathMove(ToolpathMoveKind.Cutting, new(25, 20, 5), 100)
        });
        var simulation = ToolpathSimulator.Simulate(project, new[] { path }, Options());
        var result = ToolpathSweptVolumeBuilder.Build(project, new[] { path }, simulation);

        Assert.True(result.IsSupported);
        Assert.NotEmpty(result.Segments);
        Assert.All(result.Segments, segment => Assert.Equal(ToolpathMoveKind.Cutting, segment.MoveKind));
        Assert.Equal(path.Moves[0].Position, result.Segments[0].Start);
        Assert.Equal(path.Moves[1].Position, result.Segments[^1].End);
        Assert.All(result.Segments, segment => Assert.Equal(operation.Id, segment.OperationId));
    }

    [Fact]
    public void ArcSweepUsesInterpolatedArcFramesRatherThanTheStraightChord()
    {
        var (project, operation) = Fixture();
        var path = new GeneratedOperationToolpath(operation.Id, operation.Name, new[]
        {
            new ToolpathMove(ToolpathMoveKind.Cutting, new(50, 40, -1), 100),
            new ToolpathMove(ToolpathMoveKind.Cutting, new(40, 50, -1), 100,
                new ToolpathPosition(40, 40, -1), ArcClockwise: false)
        });
        var simulation = ToolpathSimulator.Simulate(project, new[] { path }, Options(0.5));
        var result = ToolpathSweptVolumeBuilder.Build(project, new[] { path }, simulation);

        Assert.True(result.IsSupported);
        Assert.True(result.Segments.Count > 10);
        Assert.Contains(result.Segments, segment =>
            segment.End.X < 49 && segment.End.Y > 41 &&
            Math.Abs(Math.Sqrt(Math.Pow(segment.End.X - 40, 2) + Math.Pow(segment.End.Y - 40, 2)) - 10) < 0.01);
        Assert.Equal(path.Moves[1].Position, result.Segments[^1].End);
    }

    [Fact]
    public void NonZeroRotaryMotionIsExplicitlyExcluded()
    {
        var (project, operation) = Fixture();
        var path = new GeneratedOperationToolpath(operation.Id, operation.Name, new[]
        {
            new ToolpathMove(ToolpathMoveKind.Cutting, new(20, 20, -1, 0), 100),
            new ToolpathMove(ToolpathMoveKind.Cutting, new(25, 20, -1, 30), 100)
        });
        var simulation = ToolpathSimulator.Simulate(project, new[] { path }, Options());
        var result = ToolpathSweptVolumeBuilder.Build(project, new[] { path }, simulation);

        Assert.False(result.IsSupported);
        Assert.Empty(result.Segments);
        Assert.Contains("A-axis", result.Message);
    }

    [Fact]
    public void SimulationErrorsBlockSweptVolume()
    {
        var (project, operation) = Fixture();
        var path = new GeneratedOperationToolpath(operation.Id, operation.Name, new[]
        {
            new ToolpathMove(ToolpathMoveKind.Rapid, new(20, 20, 5), 1000),
            new ToolpathMove(ToolpathMoveKind.Rapid, new(20, 20, -2), 1000)
        });
        var simulation = ToolpathSimulator.Simulate(project, new[] { path }, Options());
        Assert.True(simulation.Verification.HasErrors);
        var result = ToolpathSweptVolumeBuilder.Build(project, new[] { path }, simulation);
        Assert.False(result.IsSupported);
        Assert.Empty(result.Segments);
    }

    [Fact]
    public void PreviewSamplingHasAnExplicitUpperBound()
    {
        var (project, operation) = Fixture();
        var path = new GeneratedOperationToolpath(operation.Id, operation.Name, new[]
        {
            new ToolpathMove(ToolpathMoveKind.Cutting, new(10, 20, -1), 100),
            new ToolpathMove(ToolpathMoveKind.Cutting, new(80, 20, -1), 100)
        });
        var simulation = ToolpathSimulator.Simulate(project, new[] { path }, Options(0.01));
        var result = ToolpathSweptVolumeBuilder.Build(project, new[] { path }, simulation);
        Assert.True(result.IsSupported);
        Assert.True(result.IsTruncated);
        Assert.Equal(ToolpathSweptVolumeBuilder.MaximumPreviewSegments, result.Segments.Count);
    }

    [Fact]
    public void ToolChangesKeepEachSweptIntervalBoundToItsOperationTool()
    {
        var (project, firstOperation) = Fixture();
        var secondTool = new ProjectTool { Name = "4 mm end mill", Type = "EndMill",
            Diameter = 4, CuttingLength = 8, Flutes = 2, FeedRate = 120, PlungeRate = 60,
            SpindleSpeedRpm = 1200, MaxStepDown = 2, MaxStepOver = 2 };
        var secondOperation = new ProjectOperation { Name = "Second tool", Type = "Profile",
            ToolId = secondTool.Id, Enabled = true, Order = 2, Depth = 2, StepDown = 1, StepOver = 2 };
        project.Tools.Add(secondTool);
        project.Operations.Add(secondOperation);

        var firstPath = new GeneratedOperationToolpath(firstOperation.Id, firstOperation.Name, new[]
        {
            new ToolpathMove(ToolpathMoveKind.Rapid, new(20, 20, 5), 1000),
            new ToolpathMove(ToolpathMoveKind.Cutting, new(25, 20, 5), 100)
        });
        var secondPath = new GeneratedOperationToolpath(secondOperation.Id, secondOperation.Name, new[]
        {
            new ToolpathMove(ToolpathMoveKind.Rapid, new(40, 30, 5), 1000),
            new ToolpathMove(ToolpathMoveKind.Rapid, new(45, 30, 5), 1000)
        });
        var simulation = ToolpathSimulator.Simulate(project, new[] { firstPath, secondPath }, Options());
        var result = ToolpathSweptVolumeBuilder.Build(project, new[] { firstPath, secondPath }, simulation);

        Assert.True(result.IsSupported);
        Assert.Contains(result.Segments, segment => segment.OperationId == firstOperation.Id && segment.ToolId == project.Tools[0].Id);
        Assert.Contains(result.Segments, segment => segment.OperationId == secondOperation.Id && segment.ToolId == secondTool.Id);
        Assert.All(result.Segments.Where(segment => segment.OperationId == firstOperation.Id),
            segment => Assert.Equal(project.Tools[0].Id, segment.ToolId));
        Assert.All(result.Segments.Where(segment => segment.OperationId == secondOperation.Id),
            segment => Assert.Equal(secondTool.Id, segment.ToolId));
    }

}
