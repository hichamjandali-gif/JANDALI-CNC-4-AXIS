using JandaliCnc4Axis.Core.Cam;
using JandaliCnc4Axis.Core.Drawing;
using JandaliCnc4Axis.Core.Projects;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class CamValidatorTests
{
    private static ProjectDocument ValidProject()
    {
        var tool = new ProjectTool
        {
            Name = "6 mm End Mill", Type = "EndMill", Diameter = 6, Flutes = 2,
            CuttingLength = 18, FeedRate = 600, PlungeRate = 180,
            SpindleSpeedRpm = 12000, MaxStepDown = 2, MaxStepOver = 3
        };
        return new ProjectDocument
        {
            Units = "mm",
            Stock = new ProjectStock { Material = "Aluminium", Length = 100, Width = 60, Height = 12 },
            Cam = new CamSetup
            {
                WorkOriginX = 0, WorkOriginY = 0, WorkOriginZ = 0,
                ClearanceHeight = 5, SafeHeight = 10
            },
            Tools = new() { tool },
            Operations = new()
            {
                new ProjectOperation
                {
                    Name = "Outer profile", Type = "Profile", ToolId = tool.Id, Order = 1,
                    Depth = 3, StepDown = 1, StepOver = 2, StockToLeave = 0.2
                },
                new ProjectOperation
                {
                    Name = "Pocket", Type = "Pocket", ToolId = tool.Id, Order = 2,
                    Depth = 6, StepDown = 2, StepOver = 2
                },
                new ProjectOperation
                {
                    Name = "Drill", Type = "Drilling", ToolId = tool.Id, Order = 3,
                    Depth = 8, StepDown = 2, PeckDepth = 2
                },
                new ProjectOperation
                {
                    Name = "Face", Type = "Facing", ToolId = tool.Id, Order = 4,
                    Depth = 0.5, StepDown = 0.5, StepOver = 2
                }
            },
            Shapes = new() { DrawingShape.Create(DrawingShapeType.Rectangle, new Point2D(0, 0), new Point2D(40, 30)) }
        };
    }

    [Fact]
    public void EmptyDrawingProjectDoesNotInventCamSetup()
    {
        var result = CamValidator.Validate(new ProjectDocument());
        Assert.True(result.IsValid);
    }

    [Fact]
    public void CamOperationsRequireExplicitStockOriginAndSafeHeights()
    {
        var project = ValidProject();
        project.Stock!.Height = null;
        project.Cam!.WorkOriginZ = null;
        project.Cam.SafeHeight = null;

        var result = CamValidator.Validate(project);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("Stock height"));
        Assert.Contains(result.Errors, error => error.Contains("Work origin Z"));
        Assert.Contains(result.Errors, error => error.Contains("Safe height"));
    }

    [Fact]
    public void SafeHeightMustBeAboveClearanceHeight()
    {
        var project = ValidProject();
        project.Cam!.SafeHeight = project.Cam.ClearanceHeight;

        var result = CamValidator.Validate(project);

        Assert.Contains(result.Errors, error => error.Contains("Safe height must be greater"));
    }

    [Fact]
    public void ValidToolAndAllFourBasicOperationTypesPassValidation()
    {
        var result = CamValidator.Validate(ValidProject());

        Assert.True(result.IsValid, string.Join("; ", result.Errors));
    }

    [Fact]
    public void DrillToolDoesNotRequireLateralStepOver()
    {
        var tool = new ProjectTool
        {
            Name = "5 mm Drill", Type = "Drill", Diameter = 5, Flutes = 2,
            CuttingLength = 12, TipAngleDegrees = 118, FeedRate = 250, PlungeRate = 100,
            SpindleSpeedRpm = 4000, MaxStepDown = 1, MaxStepOver = 0
        };
        var project = ValidProject();
        project.Tools = new() { tool };
        project.Operations = new()
        {
            new ProjectOperation
            {
                Name = "Pilot hole", Type = "Drilling", ToolId = tool.Id, Order = 1,
                Depth = 8, StepDown = 1, PeckDepth = 2
            }
        };

        var result = CamValidator.Validate(project);

        Assert.True(result.IsValid, string.Join("; ", result.Errors));
    }

    [Fact]
    public void ToolFeedsSpeedsAndGeometryMustBePositiveAndWithinBounds()
    {
        var project = ValidProject();
        project.Tools[0].FeedRate = 0;
        project.Tools[0].SpindleSpeedRpm = 0;
        project.Tools[0].MaxStepOver = 7;
        project.Tools[0].CornerRadius = 4;

        var result = CamValidator.Validate(project);

        Assert.Contains(result.Errors, error => error.Contains("feed rate"));
        Assert.Contains(result.Errors, error => error.Contains("spindle speed"));
        Assert.Contains(result.Errors, error => error.Contains("maximum step-over"));
        Assert.Contains(result.Errors, error => error.Contains("corner radius"));
    }

    [Fact]
    public void OperationDepthStepDownStepOverAndDrillingPeckAreValidated()
    {
        var project = ValidProject();
        project.Operations[0].StepDown = 4;
        project.Operations[1].StepOver = 6;
        project.Operations[2].Order = 0;
        project.Operations[2].PeckDepth = 9;

        var result = CamValidator.Validate(project);

        Assert.Contains(result.Errors, error => error.Contains("step-down cannot exceed"));
        Assert.Contains(result.Errors, error => error.Contains("step-over cannot exceed"));
        Assert.Contains(result.Errors, error => error.Contains("step-down exceeds tool maximum"));
        Assert.Contains(result.Errors, error => error.Contains("order must be a positive"));
        Assert.Contains(result.Errors, error => error.Contains("peck depth cannot exceed"));
    }

    [Fact]
    public void OperationDepthCannotExceedExplicitStockHeight()
    {
        var project = ValidProject();
        project.Operations[0].Depth = 13;

        var result = CamValidator.Validate(project);

        Assert.Contains(result.Errors, error => error.Contains("depth cannot exceed the defined stock height"));
    }

    [Fact]
    public void EnabledOperationOrderMustBeUnique()
    {
        var project = ValidProject();
        project.Operations[1].Order = 1;

        var result = CamValidator.Validate(project);

        Assert.Contains(result.Errors, error => error.Contains("order values must be unique"));
    }

    [Fact]
    public void DisabledOperationsAreNotIncludedInExecutionOrder()
    {
        var project = ValidProject();
        project.Operations[1].Enabled = false;

        var ordered = CamValidator.GetEnabledOperationsInOrder(project);

        Assert.Equal(3, ordered.Count);
        Assert.Equal(new[] { 1, 3, 4 }, ordered.Select(operation => operation.Order));
    }

    [Fact]
    public void DepthPassPlannerIncludesExactFinalDepth()
    {
        var passes = CamValidator.CalculateDepthPasses(10, 3);

        Assert.Equal(new[] { 3d, 6d, 9d, 10d }, passes);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(10, 0)]
    [InlineData(double.NaN, 1)]
    [InlineData(10, double.PositiveInfinity)]
    public void DepthPassPlannerRejectsUnsafeOrNonFiniteValues(double depth, double stepDown)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CamValidator.CalculateDepthPasses(depth, stepDown));
    }
}
