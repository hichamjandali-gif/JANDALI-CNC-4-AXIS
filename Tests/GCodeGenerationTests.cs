using JandaliCnc4Axis.Core.Cam;
using JandaliCnc4Axis.Core.Projects;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class GCodeGenerationTests
{
    private static (ProjectDocument Project, ProjectOperation Operation) Fixture()
    {
        var tool = new ProjectTool { Name = "6 mm End Mill", Type = "EndMill", Diameter = 6,
            CuttingLength = 18, FeedRate = 600, PlungeRate = 180, SpindleSpeedRpm = 12000,
            MaxStepDown = 2, MaxStepOver = 3, Flutes = 2 };
        var op = new ProjectOperation { Name = "Test Profile", Type = "Profile", ToolId = tool.Id,
            Enabled = true, Depth = 2, StepDown = 1, StepOver = 2 };
        var project = new ProjectDocument
        {
            Units = "mm",
            Stock = new ProjectStock { Material = "Test", Length = 100, Width = 80, Height = 20 },
            Cam = new CamSetup { WorkOriginX = 0, WorkOriginY = 0, WorkOriginZ = 0,
                ClearanceHeight = 5, SafeHeight = 10 },
            Tools = new() { tool }, Operations = new() { op }
        };
        return (project, op);
    }

    private static GeneratedOperationToolpath Path(ProjectOperation op, params ToolpathMove[] moves) =>
        new(op.Id, op.Name, moves);

    private static ToolpathSimulationResult Verify(ProjectDocument project, GeneratedOperationToolpath path) =>
        ToolpathSimulator.Simulate(project, new[] { path });

    private static GeneratedOperationToolpath SafePath(ProjectOperation op, double? a = null) =>
        Path(op,
            new ToolpathMove(ToolpathMoveKind.Rapid, new(20, 20, 10, a), 3000),
            new ToolpathMove(ToolpathMoveKind.Cutting, new(30, 20, -1, a), 600),
            new ToolpathMove(ToolpathMoveKind.Retract, new(30, 20, 10, a), 180));



    [Fact]
    public void GeneratorRejectsProjectChangesAfterPhase11Verification()
    {
        var (project, op) = Fixture();
        var path = SafePath(op);
        var verified = Verify(project, path);
        project.Stock!.Length = 200;
        var result = GCodeGenerator.Generate(project, new[] { path }, verified);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("exact project configuration"));
    }

    [Fact]
    public void GeneratorRejectsDifferentToolpathsThanTheVerifiedSnapshot()
    {
        var (project, op) = Fixture();
        var verifiedPath = SafePath(op);
        var verified = Verify(project, verifiedPath);
        var substituted = Path(op,
            new ToolpathMove(ToolpathMoveKind.Rapid, new(50, 40, 5), 3000),
            new ToolpathMove(ToolpathMoveKind.Rapid, new(50, 40, -2), 3000));
        var result = GCodeGenerator.Generate(project, new[] { substituted }, verified);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("exact toolpaths verified"));
    }


    [Fact]
    public void SafeRetractUsesAbsoluteWorkOriginZPlusSafeHeight()
    {
        var (project, op) = Fixture();
        project.Cam!.WorkOriginZ = 100;
        var path = Path(op,
            new ToolpathMove(ToolpathMoveKind.Rapid, new(20, 20, 110), 3000),
            new ToolpathMove(ToolpathMoveKind.Cutting, new(30, 20, 99), 600),
            new ToolpathMove(ToolpathMoveKind.Retract, new(30, 20, 110), 180));
        var result = GCodeGenerator.Generate(project, new[] { path }, Verify(project, path));
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        Assert.Contains("G0 Z110", result.Code);
    }


    [Fact]
    public void Phase11RejectsArcSweepThatLeavesStockEvenWhenChordEndpointsAreInside()
    {
        var (project, op) = Fixture();
        var path = Path(op,
            new ToolpathMove(ToolpathMoveKind.Rapid, new(10, 3, 10), 3000),
            new ToolpathMove(ToolpathMoveKind.Cutting, new(3, 10, 0), 600,
                new ToolpathPosition(3, 3, 0), ArcClockwise: true));
        var report = Verify(project, path);
        Assert.Contains(report.Verification.Findings,
            finding => finding.Code == "ARC_SWEEP_OUTSIDE_STOCK");
        var result = GCodeGenerator.Generate(project, new[] { path }, report,
            new GCodeGenerationOptions { EnableArcs = true });
        Assert.False(result.IsValid);
    }

    [Fact]
    public void CollisionErrorFromPhase11BlocksGeneration()
    {
        var (project, op) = Fixture();
        var unsafePath = Path(op,
            new ToolpathMove(ToolpathMoveKind.Rapid, new(50, 40, 5), 3000),
            new ToolpathMove(ToolpathMoveKind.Rapid, new(50, 40, -2), 3000));
        var report = Verify(project, unsafePath);
        Assert.True(report.Verification.HasErrors);
        var result = GCodeGenerator.Generate(project, new[] { unsafePath }, report);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("Phase 11"));
        Assert.Empty(result.Code);
    }

    [Theory]
    [InlineData(false, "G21")]
    [InlineData(true, "G20")]
    public void HeaderUsesSelectedUnitsAndWorkOffset(bool inches, string unitsCode)
    {
        var (project, op) = Fixture();
        project.Units = inches ? "inch" : "mm";
        var path = SafePath(op);
        var result = GCodeGenerator.Generate(project, new[] { path }, Verify(project, path),
            new GCodeGenerationOptions { UseInches = inches, WorkCoordinateSystem = "G57" });
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        Assert.Contains(unitsCode, result.Code);
        Assert.Contains("G57", result.Code);
        Assert.Contains("G90", result.Code);
        Assert.Contains("G17", result.Code);
    }

    [Fact]
    public void ThreeAxisModeNeverEmitsAWord()
    {
        var (project, op) = Fixture();
        var path = SafePath(op);
        var result = GCodeGenerator.Generate(project, new[] { path }, Verify(project, path));
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        Assert.DoesNotContain(" A", result.Code);
        Assert.True(GCodeValidator.Validate(result.Code, allowA: false).IsValid);
    }

    [Fact]
    public void ExplicitIndexedAIsEmittedOnlyWhenEnabled()
    {
        var (project, op) = Fixture();
        var path = SafePath(op, 45);
        var report = Verify(project, path);
        var result = GCodeGenerator.Generate(project, new[] { path }, report,
            new GCodeGenerationOptions { EnableA = true, ExplicitAAngleDegrees = 45 });
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        Assert.Contains(" A45", result.Code);
        Assert.True(GCodeValidator.Validate(result.Code, allowA: true).IsValid);
    }

    [Theory]
    [InlineData(true, "G2")]
    [InlineData(false, "G3")]
    public void ArcMetadataProducesClockwiseAndCounterclockwiseCommands(bool clockwise, string command)
    {
        var (project, op) = Fixture();
        var path = Path(op,
            new ToolpathMove(ToolpathMoveKind.Rapid, new(10, 10, 10), 3000),
            new ToolpathMove(ToolpathMoveKind.Cutting, new(20, 10, 0), 600,
                new ToolpathPosition(15, 10, 0), ArcClockwise: clockwise));
        var result = GCodeGenerator.Generate(project, new[] { path }, Verify(project, path),
            new GCodeGenerationOptions { EnableArcs = true });
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        Assert.Contains(command + " ", result.Code);
        Assert.True(GCodeValidator.Validate(result.Code).IsValid);
    }

    [Fact]
    public void ArcMetadataFallsBackToLinearMotionWhenArcOutputIsDisabled()
    {
        var (project, op) = Fixture();
        var path = Path(op,
            new ToolpathMove(ToolpathMoveKind.Rapid, new(10, 10, 10), 3000),
            new ToolpathMove(ToolpathMoveKind.Cutting, new(20, 10, 0), 600,
                new ToolpathPosition(15, 10, 0), ArcClockwise: true));
        var result = GCodeGenerator.Generate(project, new[] { path }, Verify(project, path));
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        Assert.Contains("G1 X20 Y10 Z0 F600", result.Code);
        Assert.DoesNotContain("G2 ", result.Code);
        Assert.DoesNotContain("G3 ", result.Code);
    }

    [Fact]
    public void EveryMotionLineMapsBackToItsOperationAndMoveIndex()
    {
        var (project, op) = Fixture();
        var path = SafePath(op);
        var result = GCodeGenerator.Generate(project, new[] { path }, Verify(project, path));
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        foreach (var mapping in result.LineMap.Where(m => m.MoveIndex.HasValue))
        {
            var line = result.Code.Replace("\r\n", "\n").Split('\n')[mapping.LineNumber - 1];
            Assert.Contains(mapping.MoveKind == ToolpathMoveKind.Rapid ? "G0" : "G1", line);
            Assert.Equal(op.Id, mapping.OperationId);
        }
    }

    [Fact]
    public void ValidatorRejectsCuttingWithoutFeedAndInvalidNumbers()
    {
        var missingFeed = GCodeValidator.Validate("G21\nG90\nM3 S1000\nG1 X10 Y10 Z-1\nM5\nM30");
        Assert.False(missingFeed.IsValid);
        Assert.Contains(missingFeed.Issues, i => i.Code == "FEED_REQUIRED");
        var nonFinite = GCodeValidator.Validate("G21\nG0 XNaN\nM30");
        Assert.False(nonFinite.IsValid);
    }

    [Fact]
    public void ValidatorRejectsUnsupportedDangerousCommandsAndAWhenDisabled()
    {
        Assert.False(GCodeValidator.Validate("G21\nG28 X0\nM30").IsValid);
        Assert.Contains(GCodeValidator.Validate("G21\nG0 A90\nM30").Issues,
            i => i.Code == "A_DISABLED");
    }

    [Fact]
    public void ValidatorRejectsArcWithMismatchedRadius()
    {
        var result = GCodeValidator.Validate("G21\nG90\nM3 S1000\nG1 X10 Y0 Z0 F100\nG2 X20 Y0 I2 J0 F100\nM5\nM30");
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "ARC_RADIUS_MISMATCH");
    }
}
