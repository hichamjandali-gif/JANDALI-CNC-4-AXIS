using JandaliCnc4Axis.Core.Cam;
using JandaliCnc4Axis.Core.Drawing;
using JandaliCnc4Axis.Core.Projects;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class ProjectUnitConverterTests
{
    private static ProjectDocument BuildProject()
    {
        var tool = new ProjectTool
        {
            Name = "End Mill", Type = "EndMill", Diameter = 6, Flutes = 2,
            CuttingLength = 18, CornerRadius = 0.5, FeedRate = 600, PlungeRate = 180,
            SpindleSpeedRpm = 12000, MaxStepDown = 2, MaxStepOver = 3
        };
        return new ProjectDocument
        {
            Units = "mm",
            Grid = new ProjectGridSettings { Visible = true, Snap = true, Spacing = 10 },
            Stock = new ProjectStock { Material = "Aluminium", Length = 100, Width = 50, Height = 20 },
            Cam = new CamSetup
            {
                WorkOriginX = 10, WorkOriginY = 20, WorkOriginZ = 0,
                ClearanceHeight = 5, SafeHeight = 10
            },
            Tools = new() { tool },
            Operations = new()
            {
                new ProjectOperation
                {
                    Name = "Profile", Type = "Profile", ToolId = tool.Id, Order = 1,
                    Depth = 4, StepDown = 1, StepOver = 2, StockToLeave = 0.25,
                    Parameters = new() { ["legacyOpaqueDepth"] = 4 }
                }
            },
            Shapes = new() { DrawingShape.Create(DrawingShapeType.Line, new Point2D(0, 0), new Point2D(25.4, 50.8)) }
        };
    }

    [Fact]
    public void ConvertsAllTypedLinearDimensionsAndFeedsButPreservesRpmAndOpaqueParameters()
    {
        var source = BuildProject();

        var result = ProjectUnitConverter.Convert(source, "inch");

        Assert.True(result.IsSuccess, string.Join("; ", result.Errors));
        var converted = result.Project!;
        Assert.Equal("inch", converted.Units);
        Assert.Equal(100 / 25.4, converted.Stock!.Length!.Value, 10);
        Assert.Equal(10 / 25.4, converted.Grid.Spacing, 10);
        Assert.Equal(10 / 25.4, converted.Cam!.WorkOriginX!.Value, 10);
        Assert.Equal(10 / 25.4, converted.Cam.SafeHeight!.Value, 10);
        Assert.Equal(6 / 25.4, converted.Tools[0].Diameter, 10);
        Assert.Equal(600 / 25.4, converted.Tools[0].FeedRate, 10);
        Assert.Equal(180 / 25.4, converted.Tools[0].PlungeRate, 10);
        Assert.Equal(12000, converted.Tools[0].SpindleSpeedRpm);
        Assert.Equal(4 / 25.4, converted.Operations[0].Depth!.Value, 10);
        Assert.Equal(1 / 25.4, converted.Operations[0].StepDown!.Value, 10);
        Assert.Equal(0.25 / 25.4, converted.Operations[0].StockToLeave!.Value, 10);
        Assert.Equal(4, converted.Operations[0].Parameters["legacyOpaqueDepth"]);
        Assert.Equal(1, converted.Shapes[0].End.X, 10);
        Assert.Equal("mm", source.Units);
        Assert.Equal(6, source.Tools[0].Diameter);
    }

    [Fact]
    public void InvalidConversionLeavesSourceProjectUnchanged()
    {
        var source = BuildProject();
        source.Units = "inch";
        source.Tools[0].FeedRate = double.MaxValue;

        var result = ProjectUnitConverter.Convert(source, "inch");

        Assert.False(result.IsSuccess);
        Assert.NotEmpty(result.Errors);
        Assert.Equal("inch", source.Units);
        Assert.Equal(6, source.Tools[0].Diameter);
        Assert.Equal(double.MaxValue, source.Tools[0].FeedRate);
    }

    [Fact]
    public void RejectsUnsupportedUnitNamesWithoutChangingSource()
    {
        var source = BuildProject();

        var result = ProjectUnitConverter.Convert(source, "cm");

        Assert.False(result.IsSuccess);
        Assert.Equal("mm", source.Units);
    }
}
