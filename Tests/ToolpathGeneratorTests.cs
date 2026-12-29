using JandaliCnc4Axis.Core.Cam;
using JandaliCnc4Axis.Core.Drawing;
using JandaliCnc4Axis.Core.Projects;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class ToolpathGeneratorTests
{
    private static ProjectDocument Project(CamOperationType type, DrawingShapeType shapeType = DrawingShapeType.Rectangle)
    {
        var tool = new ProjectTool { Name = "6 mm End Mill", Type = "EndMill", Diameter = 6, Flutes = 2,
            CuttingLength = 18, FeedRate = 600, PlungeRate = 180, SpindleSpeedRpm = 12000,
            MaxStepDown = 2, MaxStepOver = 3 };
        var operation = new ProjectOperation { Name = type.ToString(), Type = type.ToString(), ToolId = tool.Id,
            Order = 1, Depth = 3, StepDown = 1, StepOver = type == CamOperationType.Drilling ? null : 2,
            PeckDepth = type == CamOperationType.Drilling ? 1 : null };
        if (type is CamOperationType.Profile or CamOperationType.Pocket) operation.Parameters["ShapeIndex"] = 0;
        if (type == CamOperationType.Drilling) { operation.Parameters["X"] = 20; operation.Parameters["Y"] = 20; }
        return new ProjectDocument
        {
            Stock = new ProjectStock { Material = "Test", Length = 100, Width = 80, Height = 20 },
            Cam = new CamSetup { WorkOriginX = 0, WorkOriginY = 0, WorkOriginZ = 0, ClearanceHeight = 5, SafeHeight = 10 },
            Tools = new() { tool }, Operations = new() { operation },
            Shapes = new() { shapeType == DrawingShapeType.Circle
                ? DrawingShape.Create(shapeType, new Point2D(50, 40), new Point2D(70, 40))
                : DrawingShape.Create(shapeType, new Point2D(10, 10), new Point2D(50, 40)) }
        };
    }


    [Fact]
    public void ProfileCircleCarriesExplicitArcCentersForOptionalG2G3Output()
    {
        var result = ToolpathGenerator.Generate(Project(CamOperationType.Profile, DrawingShapeType.Circle));
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        var arcMoves = result.Toolpaths[0].Moves.Where(move => move.ArcCenter is not null).ToArray();
        Assert.NotEmpty(arcMoves);
        Assert.All(arcMoves, move =>
        {
            Assert.Equal(50, move.ArcCenter!.X);
            Assert.Equal(40, move.ArcCenter.Y);
        });
    }

    [Fact] public void ProfileRectangleProducesDeterministicDepthPassesAndSafeRetracts()
    {
        var project = Project(CamOperationType.Profile);
        var first = ToolpathGenerator.Generate(project);
        var second = ToolpathGenerator.Generate(project);
        Assert.True(first.IsValid, string.Join("; ", first.Errors));
        Assert.Equal(first.Toolpaths[0].Moves, second.Toolpaths[0].Moves);
        Assert.Contains(first.Toolpaths[0].Moves, m => m.Kind == ToolpathMoveKind.Retract && m.Position.Z == 10);
        Assert.Equal(3, first.Toolpaths[0].Moves.Where(m => m.Kind == ToolpathMoveKind.Cutting && m.Position.Z < 0).Select(m => m.Position.Z).Distinct().Count());
    }

    [Fact] public void PocketRectangleCreatesRasterLanesInsideBoundary()
    {
        var result = ToolpathGenerator.Generate(Project(CamOperationType.Pocket));
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        Assert.Contains(result.Toolpaths[0].Moves, m => m.Kind == ToolpathMoveKind.Cutting);
        Assert.All(result.Toolpaths[0].Moves, m => Assert.InRange(m.Position.X, 0, 100));
    }

    [Fact] public void PocketCircleCreatesConcentricRings()
    {
        var result = ToolpathGenerator.Generate(Project(CamOperationType.Pocket, DrawingShapeType.Circle));
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        Assert.True(result.MoveCount > 100);
    }

    [Fact] public void DrillingRequiresExplicitHoleCoordinates()
    {
        var project = Project(CamOperationType.Drilling);
        project.Operations[0].Parameters.Clear();
        var result = ToolpathGenerator.Generate(project);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("requires a valid ShapeIndex") || e.Contains("requires an explicit"));
    }

    [Fact] public void DrillingCreatesPeckPassesWithRetracts()
    {
        var project = Project(CamOperationType.Drilling);
        project.Operations[0].StepDown = 2;
        var result = ToolpathGenerator.Generate(project);
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        Assert.Equal(3, result.Toolpaths[0].Moves.Count(m => m.Kind == ToolpathMoveKind.Cutting));
        Assert.Equal(3, result.Toolpaths[0].Moves.Count(m => m.Kind == ToolpathMoveKind.Retract));
    }

    [Fact] public void FacingStaysWithinToolCenterStockMargins()
    {
        var result = ToolpathGenerator.Generate(Project(CamOperationType.Facing));
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        Assert.All(result.Toolpaths[0].Moves, m =>
        {
            Assert.InRange(m.Position.X, 3, 97);
            Assert.InRange(m.Position.Y, 0, 80);
        });
    }

    [Fact] public void ExplicitAIndexingIsPreservedOnEveryMove()
    {
        var result = ToolpathGenerator.Generate(Project(CamOperationType.Profile), 90, -180, 180);
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        Assert.All(result.Toolpaths[0].Moves, m => Assert.Equal(90, m.Position.A));
    }

    [Fact] public void AAxisOutsideConfiguredLimitsIsRejected()
    {
        var result = ToolpathGenerator.Generate(Project(CamOperationType.Profile), 181, -180, 180);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("above the configured rotary limit"));
    }

    [Fact] public void DrillingOutsideStockIsRejected()
    {
        var project = Project(CamOperationType.Drilling);
        project.Operations[0].Parameters["X"] = 101;
        var result = ToolpathGenerator.Generate(project);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("outside the defined stock XY bounds"));
    }

    [Fact] public void ProfileOutsideStockIsRejected()
    {
        var project = Project(CamOperationType.Profile);
        project.Shapes[0] = DrawingShape.Create(DrawingShapeType.Rectangle, new Point2D(-1, 10), new Point2D(50, 40));
        var result = ToolpathGenerator.Generate(project);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("outside the defined stock XY bounds"));
    }

    [Fact] public void InvalidLeadLengthIsRejected()
    {
        var project = Project(CamOperationType.Profile);
        project.Operations[0].Parameters["LeadLength"] = double.NaN;
        var result = ToolpathGenerator.Generate(project);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("LeadLength"));
    }

    [Fact] public void UnsupportedPocketGeometryIsRejected()
    {
        var project = Project(CamOperationType.Pocket, DrawingShapeType.Line);
        var result = ToolpathGenerator.Generate(project);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("Pocket supports only"));
    }


    [Fact] public void ProfileEmitsLeadInAndLeadOutMovesWhenRequested()
    {
        var project = Project(CamOperationType.Profile);
        project.Operations[0].Parameters["LeadLength"] = 5;
        var result = ToolpathGenerator.Generate(project);
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        Assert.Contains(result.Toolpaths[0].Moves, m => m.Kind == ToolpathMoveKind.LeadIn);
        Assert.Contains(result.Toolpaths[0].Moves, m => m.Kind == ToolpathMoveKind.LeadOut);
        Assert.All(result.Toolpaths[0].Moves, m =>
        {
            Assert.InRange(m.Position.X, 0, 100);
            Assert.InRange(m.Position.Y, 0, 80);
        });
    }

    [Fact] public void ProfileLeadOutsideStockIsRejected()
    {
        var project = Project(CamOperationType.Profile);
        project.Operations[0].Parameters["LeadLength"] = 20;
        var result = ToolpathGenerator.Generate(project);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("outside the defined stock XY bounds"));
    }

    [Fact] public void InvalidProjectDoesNotGenerateAnyPath()
    {
        var project = Project(CamOperationType.Profile);
        project.Cam!.SafeHeight = null;
        var result = ToolpathGenerator.Generate(project);
        Assert.False(result.IsValid);
        Assert.Empty(result.Toolpaths);
    }
}
