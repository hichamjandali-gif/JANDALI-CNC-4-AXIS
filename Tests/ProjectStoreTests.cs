using JandaliCnc4Axis.Core.Drawing;
using JandaliCnc4Axis.Core.Projects;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class ProjectStoreTests
{
    [Fact]
    public void ProjectStore_RoundTripsGeometryUnitsGridStockToolsAndOperations()
    {
        var tool = new ProjectTool
        {
            Name = "6 mm End Mill", Type = "EndMill", Diameter = 6, Flutes = 2, CuttingLength = 18,
            FeedRate = 600, PlungeRate = 180, SpindleSpeedRpm = 12000, MaxStepDown = 2, MaxStepOver = 3
        };
        var project = new ProjectDocument
        {
            Units = "inch",
            Grid = new ProjectGridSettings { Visible = false, Snap = true, Spacing = 0.125 },
            Stock = new ProjectStock { Material = "Aluminium", Length = 4, Width = 2, Height = 0.5 },
            Cam = new JandaliCnc4Axis.Core.Cam.CamSetup { WorkOriginX = 0, WorkOriginY = 0, WorkOriginZ = 0, ClearanceHeight = 5, SafeHeight = 10 },
            Tools = new List<ProjectTool> { tool },
            Operations = new List<ProjectOperation>
            {
                new() { Name = "Roughing", Type = "Pocket", ToolId = tool.Id, Depth = 0.25, StepDown = 0.1, StepOver = 0.4, Order = 1, Parameters = new() { ["stepOver"] = 0.4, ["depth"] = 0.25 } }
            },
            Shapes = new List<DrawingShape>
            {
                new(Guid.NewGuid(), DrawingShapeType.Line, new Point2D(1, 2), new Point2D(8, 9), 15),
                new(Guid.NewGuid(), DrawingShapeType.Rectangle, new Point2D(-4, -3), new Point2D(4, 3), 30),
                new(Guid.NewGuid(), DrawingShapeType.Circle, new Point2D(0, 0), new Point2D(2, 0)),
                new(Guid.NewGuid(), DrawingShapeType.Arc, new Point2D(5, 5), new Point2D(7, 5), 45, 120)
            }
        };

        var json = System.Text.Json.JsonSerializer.Serialize(project, new System.Text.Json.JsonSerializerOptions
        {
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
        });
        var loaded = ProjectStore.LoadFromJson(json);

        Assert.True(loaded.IsSuccess, string.Join("; ", loaded.Errors));
        Assert.NotNull(loaded.Project);
        Assert.Equal(1, loaded.Project.SchemaVersion);
        Assert.Equal("inch", loaded.Project.Units);
        Assert.False(loaded.Project.Grid.Visible);
        Assert.Equal(0.125, loaded.Project.Grid.Spacing);
        Assert.Equal("Aluminium", loaded.Project.Stock!.Material);
        Assert.Equal(0, loaded.Project.Cam!.WorkOriginX);
        Assert.Equal(10, loaded.Project.Cam.SafeHeight);
        Assert.Equal(600, loaded.Project.Tools[0].FeedRate);
        Assert.Equal(12000, loaded.Project.Tools[0].SpindleSpeedRpm);
        Assert.Equal(0.1, loaded.Project.Operations[0].StepDown);
        Assert.Single(loaded.Project.Tools);
        Assert.Equal(1, loaded.Project.Operations.Count);
        Assert.Equal(tool.Id, loaded.Project.Operations[0].ToolId);
        Assert.Equal(project.Shapes.Count, loaded.Project.Shapes.Count);
        for (var index = 0; index < project.Shapes.Count; index++)
            Assert.Equal(project.Shapes[index], loaded.Project.Shapes[index]);
    }

    [Fact]
    public void ProjectStore_RejectsMalformedJsonAndUnsupportedVersionsClearly()
    {
        var malformed = ProjectStore.LoadFromJson("{ definitely not json");
        Assert.False(malformed.IsSuccess);
        Assert.Contains(malformed.Errors, error => error.Contains("invalid", StringComparison.OrdinalIgnoreCase));

        var future = ProjectStore.LoadFromJson("{\"schemaVersion\":99}");
        Assert.False(future.IsSuccess);
        Assert.True(future.IsUnsupportedVersion);
        Assert.Contains(future.Errors, error => error.Contains("version 99"));
    }

    [Fact]
    public void ProjectStore_RejectsInvalidGeometryAndSafetyCriticalDimensions()
    {
        var project = new ProjectDocument
        {
            Stock = new ProjectStock { Length = -10 },
            Shapes = new List<DrawingShape>
            {
                new(Guid.NewGuid(), DrawingShapeType.Line, new Point2D(1, 1), new Point2D(1, 1))
            }
        };
        var errors = ProjectStore.Validate(project);
        Assert.Contains(errors, error => error.Contains("geometry"));
        Assert.Contains(errors, error => error.Contains("stock.length"));
    }


    [Fact]
    public void ProjectStore_RejectsDuplicateShapeIdsAndUnknownToolReferences()
    {
        var shape = DrawingShape.Create(DrawingShapeType.Line, new Point2D(0, 0), new Point2D(5, 0));
        var project = new ProjectDocument
        {
            Shapes = new() { shape, shape },
            Tools = new()
            {
                new ProjectTool { Name = "Tool 1", Type = "EndMill", Diameter = 3, Flutes = 2 }
            },
            Operations = new()
            {
                new ProjectOperation { Name = "Cut", Type = "Profile", ToolId = Guid.NewGuid() }
            }
        };

        var errors = ProjectStore.Validate(project);

        Assert.Contains(errors, error => error.Contains("duplicate shape IDs"));
        Assert.Contains(errors, error => error.Contains("tool that does not exist"));
    }

    [Fact]
    public void ProjectStore_SaveCreatesBackupAndBackupCanBeRecovered()
    {
        var directory = Path.Combine(Path.GetTempPath(), "JandaliProjectTests", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "test" + ProjectStore.FileExtension);
        try
        {
            var first = new ProjectDocument
            {
                Shapes = new() { DrawingShape.Create(DrawingShapeType.Line, new Point2D(0, 0), new Point2D(10, 0)) }
            };
            Assert.True(ProjectStore.SaveToFile(path, first).IsSuccess);

            var second = new ProjectDocument
            {
                Units = "inch",
                Shapes = new() { DrawingShape.Create(DrawingShapeType.Circle, new Point2D(0, 0), new Point2D(3, 0)) }
            };
            var saved = ProjectStore.SaveToFile(path, second);
            Assert.True(saved.IsSuccess, string.Join("; ", saved.Errors));
            Assert.Equal(path + ".bak", saved.BackupPath);

            File.WriteAllText(path, "{ damaged project file");
            var current = ProjectStore.LoadFromFile(path);
            var backup = ProjectStore.LoadBackup(path);
            Assert.False(current.IsSuccess);
            Assert.True(backup.IsSuccess);
            Assert.Contains(current.Errors, error => error.Contains("invalid", StringComparison.OrdinalIgnoreCase));
            Assert.Equal("mm", backup.Project!.Units);
            Assert.Single(backup.Project.Shapes);
            Assert.Equal(DrawingShapeType.Line, backup.Project.Shapes[0].Type);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ProjectStore_InvalidSaveDoesNotOverwriteExistingProject()
    {
        var directory = Path.Combine(Path.GetTempPath(), "JandaliProjectTests", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "protected" + ProjectStore.FileExtension);
        try
        {
            var original = new ProjectDocument { Units = "mm" };
            Assert.True(ProjectStore.SaveToFile(path, original).IsSuccess);
            var invalid = new ProjectDocument { Units = "unknown" };
            var result = ProjectStore.SaveToFile(path, invalid);
            Assert.False(result.IsSuccess);
            var reloaded = ProjectStore.LoadFromFile(path);
            Assert.True(reloaded.IsSuccess);
            Assert.Equal("mm", reloaded.Project!.Units);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }
}
