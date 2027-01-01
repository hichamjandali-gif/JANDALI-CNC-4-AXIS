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
                [MotionAxis.Z] = new(velocity, acceleration, 1000, -500, 500),
                [MotionAxis.A] = new(90, 180, 720, -720, 720)
            },
            FourAxisEnabled = true,
            AAxisEnabled = true,
            SamplePeriodSeconds = 0.005
        };

    private static ExternalGCodeProgram RotaryProgram(double x, double a) =>
        new("rotary",
            new[] { new ExternalGCodeLine(1, "G1 X10 A90 F100", 0) },
            new[] { new ExternalGCodeMove(1, ToolpathMoveKind.Cutting,
                new ToolpathPosition(0, 0, 0, 0), new ToolpathPosition(x, 0, 0, a),
                100, null, false, 1) },
            Array.Empty<ExternalGCodeIssue>(), Array.Empty<string>(), false);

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
        Assert.Equal(0, block.Samples[0].TimeSeconds, 8);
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
    public void AOnlyMotionUsesDegreesAndDoesNotRequireRotaryRadius()
    {
        var interpreted = UnifiedGCodeInterpreter.Interpret("G21 G90\nG1 A90 F300");
        Assert.True(interpreted.IsValid);
        var plan = MotionPlanner.Plan(interpreted, Limits());
        Assert.True(plan.IsValid);
        Assert.Equal(90, plan.Blocks[0].PathLengthMm, 8);
        Assert.Equal("deg", plan.Blocks[0].PathUnit);
        Assert.Equal("deg/s", plan.Blocks[0].VelocityUnit);
        Assert.Equal("deg/s", plan.Blocks[0].Samples[^1].VelocityUnit);
        Assert.True(plan.Blocks[0].Samples[^1].Position.A.HasValue);
        Assert.Equal(90d, plan.Blocks[0].Samples[^1].Position.A!.Value, 8);
    }

    [Fact]
    public void SimultaneousXyzAndARequiresPositiveExplicitRotaryRadius()
    {
        var program = RotaryProgram(10, 90);
        var missing = MotionPlanner.Plan(program, Limits());
        Assert.False(missing.IsValid);
        Assert.Contains(missing.Issues, x => x.Code == "ROTARY_RADIUS_REQUIRED");

        var zero = MotionPlanner.Plan(program, Limits() with { RotaryRadiusMm = 0 });
        Assert.False(zero.IsValid);
        Assert.Contains(zero.Issues, x => x.Code == "ROTARY_RADIUS_REQUIRED");

        var valid = MotionPlanner.Plan(program, Limits() with { RotaryRadiusMm = 25 });
        Assert.True(valid.IsValid);
        Assert.True(valid.Blocks[0].PathLengthMm > 10);
    }

    [Fact]
    public void RejectsAnyRotaryMotionInThreeAxisMode()
    {
        var options = Limits() with { FourAxisEnabled = false, AAxisEnabled = false };
        var plan = MotionPlanner.Plan(RotaryProgram(0, 90), options);
        Assert.False(plan.IsValid);
        Assert.Contains(plan.Issues, x => x.Code == "A_AXIS_DISABLED");
    }

    [Fact]
    public void AngularAndLinearPathUnitsCannotBlendAcrossTheirBoundary()
    {
        var program = new ExternalGCodeProgram("mixed-units",
            new[] { new ExternalGCodeLine(1, "G1 A90 F300", 0), new ExternalGCodeLine(2, "G1 X10 F300", 1) },
            new[]
            {
                new ExternalGCodeMove(1, ToolpathMoveKind.Cutting, new ToolpathPosition(0,0,0,0), new ToolpathPosition(0,0,0,90), 300, null, false, 1),
                new ExternalGCodeMove(2, ToolpathMoveKind.Cutting, new ToolpathPosition(0,0,0,90), new ToolpathPosition(10,0,0,90), 300, null, false, 2)
            },
            Array.Empty<ExternalGCodeIssue>(), Array.Empty<string>(), false);
        var plan = MotionPlanner.Plan(program, Limits());
        Assert.True(plan.IsValid);
        Assert.Equal(0, plan.Blocks[0].ExitVelocity, 8);
        Assert.Equal(0, plan.Blocks[1].EntryVelocity, 8);
    }

    [Fact]
    public void G61ForcesZeroJunctionSpeedWhileG64AllowsSafeCornerBlend()
    {
        var exact = UnifiedGCodeInterpreter.Interpret("G61\nG1 X10 F600\nG1 Y10");
        var continuous = UnifiedGCodeInterpreter.Interpret("G64\nG1 X10 F600\nG1 Y10");
        Assert.True(exact.IsValid);
        Assert.True(continuous.IsValid);
        var exactPlan = MotionPlanner.Plan(exact, Limits());
        var continuousPlan = MotionPlanner.Plan(continuous, Limits());
        Assert.True(exactPlan.IsValid);
        Assert.True(continuousPlan.IsValid);
        Assert.Equal(0, exactPlan.Blocks[0].ExitVelocity, 8);
        Assert.True(continuousPlan.Blocks[0].ExitVelocity > 0);
    }

    [Fact]
    public void M0AndSingleBlockForceStopsAndM1IsOptional()
    {
        var m0 = UnifiedGCodeInterpreter.Interpret("G64\nG1 X10 F600\nM0\nG1 Y10");
        var m1 = UnifiedGCodeInterpreter.Interpret("G64\nG1 X10 F600\nM1\nG1 Y10");
        Assert.True(m0.IsValid);
        Assert.True(m1.IsValid);
        Assert.Equal(0, MotionPlanner.Plan(m0, Limits()).Blocks[0].ExitVelocity, 8);
        Assert.True(MotionPlanner.Plan(m1, Limits()).Blocks[0].ExitVelocity > 0);
        Assert.Equal(0, MotionPlanner.Plan(m1, Limits() with { OptionalStopEnabled = true }).Blocks[0].ExitVelocity, 8);
        Assert.Equal(0, MotionPlanner.Plan(m1, Limits() with { SingleBlock = true }).Blocks[0].ExitVelocity, 8);
    }

    [Fact]
    public void SingleBlockDoesNotStopInsideOneExpandedSourceBlock()
    {
        var program = new ExternalGCodeProgram("arc-expansion",
            new[] { new ExternalGCodeLine(1, "G2 ...", 0, null, true) },
            new[]
            {
                new ExternalGCodeMove(1, ToolpathMoveKind.Cutting, new ToolpathPosition(0,0,0), new ToolpathPosition(10,0,0), 600, null, false, 1),
                new ExternalGCodeMove(1, ToolpathMoveKind.Cutting, new ToolpathPosition(10,0,0), new ToolpathPosition(20,0,0), 600, null, false, 1)
            },
            Array.Empty<ExternalGCodeIssue>(), Array.Empty<string>(), false);
        var plan = MotionPlanner.Plan(program, Limits() with { SingleBlock = true });
        Assert.True(plan.IsValid);
        Assert.True(plan.Blocks[0].ExitVelocity > 0);
        Assert.Equal(0, plan.Blocks[^1].ExitVelocity, 8);
    }

    [Fact]
    public void SCurveIsJerkLimitedAndDoesNotFallBackToTrapezoid()
    {
        var program = UnifiedGCodeInterpreter.Interpret("G1 X100 F600").Program;
        var options = Limits() with { CurveType = MotionCurveType.SCurve };
        var plan = MotionPlanner.Plan(program, options);
        Assert.True(plan.IsValid);
        var samples = plan.Blocks[0].Samples;
        Assert.True(samples.Count > 10);
        Assert.Equal(0, samples[^1].VelocityMmPerSecond, 8);
        Assert.All(samples, sample => Assert.True(double.IsFinite(sample.AccelerationMmPerSecondSquared)));
        for (var i = 1; i < samples.Count; i++)
        {
            var dt = samples[i].TimeSeconds - samples[i - 1].TimeSeconds;
            if (dt > 1e-8)
                Assert.True(Math.Abs(samples[i].AccelerationMmPerSecondSquared -
                    samples[i - 1].AccelerationMmPerSecondSquared) / dt <= 1000.1);
        }
    }

    [Fact]
    public void FeedHoldCreatesAControlledDecelerationToZeroAtSegmentEnd()
    {
        var program = UnifiedGCodeInterpreter.Interpret("G1 X100 F600").Program;
        var options = Limits() with { CurveType = MotionCurveType.SCurve };
        var plan = MotionPlanner.Plan(program, options);
        Assert.True(plan.IsValid);
        var current = plan.Blocks[0].Samples[10];
        Assert.True(current.VelocityMmPerSecond > 0);
        var hold = MotionPlanner.CreateFeedHoldDeceleration(current.Position, plan.Blocks[0].End,
            plan.Blocks[0].SourceLine, current.VelocityMmPerSecond, options);
        Assert.True(hold.IsValid);
        Assert.Equal(0, hold.Blocks[0].ExitVelocity, 8);
        Assert.Equal(100, hold.Blocks[0].Samples[^1].Position.X, 8);
        Assert.Equal(0, hold.Blocks[0].Samples[^1].VelocityMmPerSecond, 8);
    }

    [Fact]
    public void InterpreterPreservesG61G64AndRotaryAInModalAndMotionData()
    {
        var result = UnifiedGCodeInterpreter.Interpret("G61\nG1 A45 F300\nG64\nG1 A90");
        Assert.True(result.IsValid);
        Assert.Equal(61, result.ModalStates.First(x => x.SourceLine == 2).PathControlMode);
        Assert.Equal(64, result.ModalStates.First(x => x.SourceLine == 4).PathControlMode);
        Assert.True(result.Program.Moves[^1].End.A.HasValue);
        Assert.Equal(90d, result.Program.Moves[^1].End.A!.Value, 8);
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
