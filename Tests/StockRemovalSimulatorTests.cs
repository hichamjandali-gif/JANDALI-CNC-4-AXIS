using Xunit;
using JandaliCnc4Axis.Core.Cam;
using JandaliCnc4Axis.Core.Projects;

namespace JandaliCnc4Axis.Tests;

public sealed class StockRemovalSimulatorTests
{
    [Fact]
    public void CuttingSegmentsRemoveVoxelsWithoutMutatingProjectOrPaths()
    {
        var (project, paths) = CreateFixture();
        var originalStockLength = project.Stock!.Length;
        var result = StockRemovalSimulator.Simulate(project, paths, 24);

        Assert.True(result.IsValid);
        Assert.True(result.HasRemoval);
        Assert.True(result.RemovedVoxelCount > 0);
        Assert.Equal(originalStockLength, project.Stock.Length);
        Assert.Equal(4, project.Tools[0].Diameter);
        Assert.Equal(3, paths[0].Moves.Count);
    }

    [Fact]
    public void RapidOnlyMovesDoNotRemoveMaterial()
    {
        var (project, paths) = CreateFixture();
        var rapidOnly = new[]
        {
            new GeneratedOperationToolpath(paths[0].OperationId, paths[0].OperationName,
                new[] { new ToolpathMove(ToolpathMoveKind.Rapid, new ToolpathPosition(5, 10, 2), 1000),
                        new ToolpathMove(ToolpathMoveKind.Rapid, new ToolpathPosition(15, 10, 2), 1000) })
        };

        var result = StockRemovalSimulator.Simulate(project, rapidOnly, 24);

        Assert.True(result.IsValid);
        Assert.False(result.HasRemoval);
        Assert.Contains(result.Warnings, warning => warning.Contains("No stock voxels"));
    }

    [Fact]
    public void NonZeroRotaryMotionIsExplicitlyNotSimulated()
    {
        var (project, paths) = CreateFixture();
        var rotary = new[]
        {
            new GeneratedOperationToolpath(paths[0].OperationId, paths[0].OperationName,
                new[] { new ToolpathMove(ToolpathMoveKind.Rapid, new ToolpathPosition(5, 10, 1, 0), 1000),
                        new ToolpathMove(ToolpathMoveKind.Cutting, new ToolpathPosition(15, 10, -5, 45), 500) })
        };

        var result = StockRemovalSimulator.Simulate(project, rotary, 24);

        Assert.True(result.IsValid);
        Assert.False(result.HasRemoval);
        Assert.Contains(result.Warnings, warning => warning.Contains("A-axis rotation"));
    }

    [Fact]
    public void CuttingOutsideStockIsRejectedWithoutPartialRemoval()
    {
        var (project, paths) = CreateFixture();
        var outside = new[]
        {
            new GeneratedOperationToolpath(paths[0].OperationId, paths[0].OperationName,
                new[] { new ToolpathMove(ToolpathMoveKind.Rapid, new ToolpathPosition(5, 10, 1), 1000),
                        new ToolpathMove(ToolpathMoveKind.Cutting, new ToolpathPosition(25, 10, -5), 500) })
        };

        var result = StockRemovalSimulator.Simulate(project, outside, 24);

        Assert.False(result.IsValid);
        Assert.False(result.HasRemoval);
        Assert.Contains(result.Errors, error => error.Contains("outside the stock XY bounds"));
    }

    [Fact]
    public void ArcMovesAreSampledIntoAContinuousPocketApproximation()
    {
        var (project, paths) = CreateFixture();
        var arc = new[]
        {
            new GeneratedOperationToolpath(paths[0].OperationId, paths[0].OperationName,
                new[] { new ToolpathMove(ToolpathMoveKind.Rapid, new ToolpathPosition(15, 10, 1), 1000),
                        new ToolpathMove(ToolpathMoveKind.Cutting, new ToolpathPosition(10, 15, -4), 500,
                            new ToolpathPosition(10, 10, -4), ArcClockwise: false) })
        };

        var result = StockRemovalSimulator.Simulate(project, arc, 24);

        Assert.True(result.IsValid);
        Assert.True(result.HasRemoval);
    }

    private static (ProjectDocument Project, IReadOnlyList<GeneratedOperationToolpath> Paths) CreateFixture()
    {
        var tool = new ProjectTool { Name = "4mm End Mill", Type = "EndMill", Diameter = 4, CuttingLength = 6 };
        var operation = new ProjectOperation { Name = "Profile", Type = "Profile", ToolId = tool.Id };
        var project = new ProjectDocument
        {
            Stock = new ProjectStock { Length = 20, Width = 20, Height = 10 },
            Cam = new CamSetup { WorkOriginX = 0, WorkOriginY = 0, WorkOriginZ = 0 },
            Tools = new List<ProjectTool> { tool },
            Operations = new List<ProjectOperation> { operation }
        };
        var path = new GeneratedOperationToolpath(operation.Id, operation.Name, new[]
        {
            new ToolpathMove(ToolpathMoveKind.Rapid, new ToolpathPosition(5, 10, 1), 1000),
            new ToolpathMove(ToolpathMoveKind.Cutting, new ToolpathPosition(5, 10, -5), 500),
            new ToolpathMove(ToolpathMoveKind.Cutting, new ToolpathPosition(15, 10, -5), 500)
        });
        return (project, new[] { path });
    }
}
