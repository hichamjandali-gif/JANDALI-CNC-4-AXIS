using JandaliCnc4Axis.Core.Cam;
using JandaliCnc4Axis.Core.Projects;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class ToolpathSimulatorTests
{
    private static (ProjectDocument Project, ProjectOperation Operation) Fixture(double flute = 10)
    {
        var tool = new ProjectTool { Name = "Test end mill", Type = "EndMill", Diameter = 6,
            CuttingLength = flute, FeedRate = 100, PlungeRate = 50, MaxStepDown = 2,
            MaxStepOver = 3, Flutes = 2, SpindleSpeedRpm = 1000 };
        var operation = new ProjectOperation { Name = "Simulation", Type = "Profile",
            ToolId = tool.Id, Enabled = true, Depth = 2, StepDown = 1, StepOver = 2 };
        var project = new ProjectDocument
        {
            Stock = new ProjectStock { Material = "Test", Length = 100, Width = 80, Height = 20 },
            Cam = new CamSetup { WorkOriginX = 0, WorkOriginY = 0, WorkOriginZ = 0,
                ClearanceHeight = 5, SafeHeight = 10 },
            Tools = new() { tool }, Operations = new() { operation }
        };
        return (project, operation);
    }

    private static ToolpathSimulationOptions FullyConfigured() => new()
    {
        RapidRate = 1000, MaximumInterpolationStep = 1,
        XLimits = new SimulationAxisLimits(0, 100),
        YLimits = new SimulationAxisLimits(0, 80),
        ZLimits = new SimulationAxisLimits(-20, 20),
        ALimits = new SimulationAxisLimits(-180, 180),
        HolderDiameter = 12, HolderLength = 20, ToolStickout = 10
    };

    private static GeneratedOperationToolpath Path(ProjectOperation op, params ToolpathMove[] moves) =>
        new(op.Id, op.Name, moves);

    [Fact]
    public void RapidSegmentPassingThroughStockIsFatal()
    {
        var (project, op) = Fixture();
        var path = Path(op,
            new ToolpathMove(ToolpathMoveKind.Rapid, new(50, 40, 5), 1000),
            new ToolpathMove(ToolpathMoveKind.Rapid, new(50, 40, -2), 1000));
        var result = ToolpathSimulator.Simulate(project, new[] { path }, FullyConfigured());
        Assert.True(result.Verification.HasErrors);
        Assert.Contains(result.Verification.Findings, x => x.Code == "RAPID_THROUGH_STOCK");
    }

    [Fact]
    public void CutterRadiusCrossingStockBoundaryIsFatal()
    {
        var (project, op) = Fixture();
        var path = Path(op,
            new ToolpathMove(ToolpathMoveKind.Cutting, new(1, 20, -1), 100),
            new ToolpathMove(ToolpathMoveKind.Cutting, new(20, 20, -1), 100));
        var result = ToolpathSimulator.Simulate(project, new[] { path }, FullyConfigured());
        Assert.Contains(result.Verification.Findings, x =>
            x.Code is "CUTTER_OUTSIDE_STOCK" or "SWEPT_CUTTER_OUTSIDE_STOCK");
    }

    [Fact]
    public void CuttingDeeperThanFluteLengthIsFatal()
    {
        var (project, op) = Fixture(flute: 4);
        var path = Path(op,
            new ToolpathMove(ToolpathMoveKind.Cutting, new(30, 30, -1), 100),
            new ToolpathMove(ToolpathMoveKind.Cutting, new(40, 30, -8), 100));
        var result = ToolpathSimulator.Simulate(project, new[] { path }, FullyConfigured());
        Assert.Contains(result.Verification.Findings, x => x.Code == "FLUTE_LENGTH_EXCEEDED");
    }

    [Fact]
    public void FeedAndRapidDistancesAndTimesAreCalculatedSeparately()
    {
        var (project, op) = Fixture();
        var path = Path(op,
            new ToolpathMove(ToolpathMoveKind.Rapid, new(20, 20, 5), 1000),
            new ToolpathMove(ToolpathMoveKind.Rapid, new(30, 20, 5), 1000),
            new ToolpathMove(ToolpathMoveKind.Cutting, new(40, 20, 5), 100));
        var result = ToolpathSimulator.Simulate(project, new[] { path }, FullyConfigured());
        Assert.Equal(10, result.RapidDistance, 6);
        Assert.Equal(10, result.FeedDistance, 6);
        Assert.Equal(0.6, result.RapidTimeSeconds, 6);
        Assert.Equal(6, result.FeedTimeSeconds, 6);
        Assert.Equal(6.6, result.TotalTimeSeconds, 6);
    }

    [Fact]
    public void SimulationFramesAdvanceDeterministicallyAlongSegment()
    {
        var (project, op) = Fixture();
        var path = Path(op,
            new ToolpathMove(ToolpathMoveKind.Rapid, new(10, 10, 5), 1000),
            new ToolpathMove(ToolpathMoveKind.Cutting, new(14, 10, 5), 100));
        var first = ToolpathSimulator.Simulate(project, new[] { path }, FullyConfigured());
        var second = ToolpathSimulator.Simulate(project, new[] { path }, FullyConfigured());
        Assert.Equal(first.Frames, second.Frames);
        Assert.Contains(first.Frames, f => f.Position.X == 12);
        Assert.Equal(14, first.Frames[^1].Position.X);
        Assert.True(first.Frames[^1].ElapsedSeconds > first.Frames[0].ElapsedSeconds);
    }

    [Fact]
    public void MissingHolderDimensionsAndMachineLimitsAreWarningsNotSilentPasses()
    {
        var (project, op) = Fixture();
        var path = Path(op, new ToolpathMove(ToolpathMoveKind.Rapid, new(20, 20, 10), 1000));
        var result = ToolpathSimulator.Simulate(project, new[] { path },
            new ToolpathSimulationOptions { RapidRate = 1000, MaximumInterpolationStep = 1 });
        Assert.True(result.Verification.HasWarnings);
        Assert.Contains(result.Verification.Findings, x => x.Code == "HOLDER_NOT_DEFINED");
        Assert.Contains(result.Verification.Findings, x => x.Code == "MACHINE_LIMITS_NOT_CONFIGURED");
    }

    [Fact]
    public void ExplicitAValueOutsideConfiguredTravelIsFatal()
    {
        var (project, op) = Fixture();
        var path = Path(op,
            new ToolpathMove(ToolpathMoveKind.Rapid, new(20, 20, 10, 190), 1000));
        var result = ToolpathSimulator.Simulate(project, new[] { path }, FullyConfigured());
        Assert.Contains(result.Verification.Findings, x => x.Code == "MACHINE_TRAVEL_LIMIT");
    }

    [Fact]
    public void HolderEnvelopeIntersectionWithStockIsFatal()
    {
        var (project, op) = Fixture(flute: 4);
        var path = Path(op, new ToolpathMove(ToolpathMoveKind.Cutting, new(40, 30, -8), 100));
        var result = ToolpathSimulator.Simulate(project, new[] { path }, new ToolpathSimulationOptions
        {
            RapidRate = 1000, MaximumInterpolationStep = 1,
            XLimits = new SimulationAxisLimits(0, 100), YLimits = new SimulationAxisLimits(0, 80),
            ZLimits = new SimulationAxisLimits(-20, 20), ALimits = new SimulationAxisLimits(-180, 180),
            HolderDiameter = 12, HolderLength = 20, ToolStickout = 4
        });
        Assert.Contains(result.Verification.Findings, x => x.Code == "HOLDER_COLLISION");
    }

    [Fact]
    public void ControlledRetractIsNotClassifiedAsRapidTravel()
    {
        var (project, op) = Fixture();
        var path = Path(op,
            new ToolpathMove(ToolpathMoveKind.Cutting, new(40, 30, -2), 100),
            new ToolpathMove(ToolpathMoveKind.Retract, new(40, 30, 5), 50));
        var result = ToolpathSimulator.Simulate(project, new[] { path }, FullyConfigured());
        Assert.Equal(0, result.RapidDistance);
        Assert.True(result.FeedDistance > 0);
        Assert.DoesNotContain(result.Verification.Findings, x => x.Code == "RAPID_THROUGH_STOCK");
    }

    [Fact]
    public void IncompleteMachineLimitsAreFatalRatherThanIgnored()
    {
        var (project, op) = Fixture();
        var path = Path(op, new ToolpathMove(ToolpathMoveKind.Rapid, new(20, 20, 10), 1000));
        var result = ToolpathSimulator.Simulate(project, new[] { path }, new ToolpathSimulationOptions
        {
            RapidRate = 1000, MaximumInterpolationStep = 1,
            XLimits = new SimulationAxisLimits(10, null)
        });
        Assert.Contains(result.Verification.Findings, x => x.Code == "INVALID_MACHINE_LIMITS");
    }

    [Fact]
    public void ToolStickoutCannotBeShorterThanFluteLength()
    {
        var (project, op) = Fixture(flute: 10);
        var path = Path(op, new ToolpathMove(ToolpathMoveKind.Rapid, new(40, 30, 5), 1000));
        var result = ToolpathSimulator.Simulate(project, new[] { path }, new ToolpathSimulationOptions
        {
            RapidRate = 1000, MaximumInterpolationStep = 1,
            XLimits = new SimulationAxisLimits(0, 100), YLimits = new SimulationAxisLimits(0, 80),
            ZLimits = new SimulationAxisLimits(-20, 20), ALimits = new SimulationAxisLimits(-180, 180),
            HolderDiameter = 12, HolderLength = 20, ToolStickout = 6
        });
        Assert.Contains(result.Verification.Findings, x => x.Code == "TOOL_STICKOUT_SHORTER_THAN_FLUTE");
    }

    [Fact]
    public void IndexedRotaryAxisIsInterpolatedAndTimedSeparately()
    {
        var (project, op) = Fixture();
        var path = Path(op,
            new ToolpathMove(ToolpathMoveKind.Rapid, new(40, 30, 5, 0), 1000),
            new ToolpathMove(ToolpathMoveKind.Cutting, new(40, 30, 5, 90), 100));
        var options = FullyConfigured();
        var result = ToolpathSimulator.Simulate(project, new[] { path }, options);
        Assert.Equal(90, result.RotaryTravelDegrees);
        Assert.Equal(60, result.FeedTimeSeconds, 6);
        Assert.Equal(90, result.Frames.Count);
        Assert.Equal(90, result.Frames[^1].Position.A);
    }
}
