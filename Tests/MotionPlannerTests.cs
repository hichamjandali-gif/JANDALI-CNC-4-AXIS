using JandaliCnc4Axis.Core.Cam;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class MotionPlannerTests
{
    private static MotionPlannerOptions Limits(double velocity = 100, double acceleration = 200) =>
        new()
        {
            AxisLimits = new Dictionary<MotionAxis, AxisKinematicLimits>
            {
                [MotionAxis.X] = new(velocity, acceleration, 1000, -500, 500),
                [MotionAxis.Y] = new(velocity, acceleration, 1000, -500, 500),
                [MotionAxis.Z] = new(velocity, acceleration, 1000, -500, 500)
            },
            SamplePeriodSeconds = 0.01
        };

    [Fact]
    public void PlansFiniteTrapezoidAndPreservesExactEndpoint()
    {
        var program = UnifiedGCodeInterpreter.Interpret("G21 G90\nG1 X100 F300\nM30").Program;
        var plan = MotionPlanner.Plan(program, Limits());
        Assert.True(plan.IsValid);
        var block = Assert.Single(plan.Blocks);
        Assert.True(block.DurationSeconds > 0);
        Assert.Equal(100, block.Samples[^1].Position.X, 8);
        Assert.Equal(0, block.Samples[^1].VelocityMmPerSecond, 8);
        Assert.Equal(1, block.Samples[0].TimeSeconds, 8);
    }

    [Fact]
    public void RejectsMissingAxisLimitsInsteadOfInventingMachineDefaults()
    {
        var program = UnifiedGCodeInterpreter.Interpret("G1 X10 Y10 F100").Program;
        var options = new MotionPlannerOptions
        {
            AxisLimits = new Dictionary<MotionAxis, AxisKinematicLimits>
            {
                [MotionAxis.X] = new(100, 200, 1000)
            }
        };
        var plan = MotionPlanner.Plan(program, options);
        Assert.False(plan.IsValid);
        Assert.Contains(plan.Issues, issue => issue.Code == "AXIS_LIMITS_REQUIRED");
    }

    [Fact]
    public void RejectsRotaryMotionUntilExplicitKinematicsAreImplemented()
    {
        var program = new ExternalGCodeProgram("rotary",
            new[] { new ExternalGCodeLine(1, "G1 X10 A90 F100", 0) },
            new[] { new ExternalGCodeMove(1, ToolpathMoveKind.Cutting,
                new ToolpathPosition(0, 0, 0, 0), new ToolpathPosition(10, 0, 0, 90),
                100, null, false, 1) },
            Array.Empty<ExternalGCodeIssue>(), Array.Empty<string>(), false);
        var plan = MotionPlanner.Plan(program, Limits());
        Assert.False(plan.IsValid);
        Assert.Contains(plan.Issues, issue => issue.Code == "ROTARY_NOT_YET_SUPPORTED");
    }

    [Fact]
    public void RejectsInvalidSamplePeriod()
    {
        var program = UnifiedGCodeInterpreter.Interpret("G1 X10 F100").Program;
        var plan = MotionPlanner.Plan(program, new MotionPlannerOptions { SamplePeriodSeconds = double.NaN });
        Assert.False(plan.IsValid);
        Assert.Equal("OPTIONS_INVALID", Assert.Single(plan.Issues).Code);
    }
}
