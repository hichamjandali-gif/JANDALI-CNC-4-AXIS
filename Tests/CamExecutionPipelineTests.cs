using JandaliCnc4Axis.Core.Cam;
using JandaliCnc4Axis.Core.Drawing;
using JandaliCnc4Axis.Core.Projects;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class CamExecutionPipelineTests
{
    private static (ProjectDocument Project, GeneratedOperationToolpath[] Paths, ToolpathSimulationResult Verification) VerifiedFixture(
        bool includeHolder = true)
    {
        var tool = new ProjectTool
        {
            Name = "6 mm End Mill", Type = "EndMill", Diameter = 6, Flutes = 2,
            CuttingLength = 10, FeedRate = 120, PlungeRate = 60,
            MaxStepDown = 2, MaxStepOver = 3, SpindleSpeedRpm = 6000
        };
        var operation = new ProjectOperation
        {
            Name = "CAM contour", Type = "Profile", ToolId = tool.Id,
            Depth = 2, StepDown = 1, StepOver = 2
        };
        operation.Parameters["ShapeIndex"] = 0;
        var project = new ProjectDocument
        {
            Stock = new ProjectStock { Material = "Test", Length = 100, Width = 80, Height = 20 },
            Cam = new CamSetup
            {
                WorkOriginX = 0, WorkOriginY = 0, WorkOriginZ = 0,
                ClearanceHeight = 5, SafeHeight = 10
            },
            Tools = new() { tool },
            Operations = new() { operation },
            Shapes = new() { DrawingShape.Create(DrawingShapeType.Rectangle, new Point2D(10, 10), new Point2D(50, 40)) }
        };
        var paths = new[]
        {
            new GeneratedOperationToolpath(operation.Id, operation.Name, new[]
            {
                new ToolpathMove(ToolpathMoveKind.Rapid, new ToolpathPosition(20, 20, 10), 100),
                new ToolpathMove(ToolpathMoveKind.Cutting, new ToolpathPosition(30, 20, 10), 120)
            })
        };
        var simulationOptions = new ToolpathSimulationOptions
        {
            RapidRate = 3000, MaximumInterpolationStep = 1,
            XLimits = new SimulationAxisLimits(0, 100),
            YLimits = new SimulationAxisLimits(0, 80),
            ZLimits = new SimulationAxisLimits(-20, 20),
            ALimits = new SimulationAxisLimits(-180, 180),
            HolderDiameter = includeHolder ? 12 : null,
            HolderLength = includeHolder ? 20 : null,
            ToolStickout = includeHolder ? 12 : null
        };
        var verification = ToolpathSimulator.Simulate(project, paths, simulationOptions);
        return (project, paths, verification);
    }

    private static MotionPlannerOptions Planner() => new()
    {
        AxisLimits = new Dictionary<MotionAxis, AxisKinematicLimits>
        {
            [MotionAxis.X] = new(100, 500, 5000, 0, 100),
            [MotionAxis.Y] = new(100, 500, 5000, 0, 80),
            [MotionAxis.Z] = new(100, 500, 5000, -20, 20)
        },
        SamplePeriodSeconds = 0.02
    };

    [Fact]
    public void PreparesVerifiedCamThroughSharedMotionPlanner()
    {
        var (project, paths, verification) = VerifiedFixture();
        Assert.False(verification.Verification.HasErrors);
        Assert.False(verification.Verification.HasWarnings);

        var result = CamExecutionPipeline.Prepare(project, paths, verification,
            new ToolpathPosition(10, 20, 10), Planner());

        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        var prepared = Assert.IsType<PreparedCamExecution>(result.Prepared);
        Assert.Equal(prepared.CamProgram.Program.Moves.Count, prepared.MotionPlan.Blocks.Count);
        Assert.Equal(paths[0].OperationId, prepared.CamProgram.Sources[0].OperationId);
        Assert.Equal(verification.VerifiedProjectFingerprint, prepared.Verification.VerifiedProjectFingerprint);
    }

    [Fact]
    public void RejectsMissingOrErrorBearingVerification()
    {
        var (project, paths, verification) = VerifiedFixture();
        Assert.False(CamExecutionPipeline.Prepare(project, paths, null,
            new ToolpathPosition(10, 20, 10), Planner()).IsValid);

        var bad = verification with
        {
            Verification = new ToolpathVerificationReport(new[]
            {
                new SimulationFinding(SimulationSeverity.Error, "TEST_COLLISION", "Collision")
            })
        };
        Assert.False(CamExecutionPipeline.Prepare(project, paths, bad,
            new ToolpathPosition(10, 20, 10), Planner()).IsValid);
    }

    [Fact]
    public void RejectsStaleProjectAndToolpathFingerprints()
    {
        var (project, paths, verification) = VerifiedFixture();
        project.ModifiedUtc = project.ModifiedUtc.AddSeconds(1);
        Assert.False(CamExecutionPipeline.Prepare(project, paths, verification,
            new ToolpathPosition(10, 20, 10), Planner()).IsValid);

        var (project2, paths2, verification2) = VerifiedFixture();
        var changed = new[]
        {
            new GeneratedOperationToolpath(paths2[0].OperationId, paths2[0].OperationName,
                new[]
                {
                    new ToolpathMove(ToolpathMoveKind.Rapid, new ToolpathPosition(21, 20, 10), 100),
                    paths2[0].Moves[1]
                })
        };
        Assert.False(CamExecutionPipeline.Prepare(project2, changed, verification2,
            new ToolpathPosition(10, 20, 10), Planner()).IsValid);
    }

    [Fact]
    public void RequiresExplicitAcknowledgementOfVerificationWarnings()
    {
        var (project, paths, _) = VerifiedFixture(includeHolder: false);
        var warningVerification = ToolpathSimulator.Simulate(project, paths,
            new ToolpathSimulationOptions
            {
                RapidRate = 3000, MaximumInterpolationStep = 1,
                XLimits = new SimulationAxisLimits(0, 100),
                YLimits = new SimulationAxisLimits(0, 80),
                ZLimits = new SimulationAxisLimits(-20, 20)
            });
        Assert.True(warningVerification.Verification.HasWarnings);
        Assert.False(CamExecutionPipeline.Prepare(project, paths, warningVerification,
            new ToolpathPosition(10, 20, 10), Planner()).IsValid);
        var acknowledged = CamExecutionPipeline.Prepare(project, paths, warningVerification,
            new ToolpathPosition(10, 20, 10), Planner(), acknowledgeVerificationWarnings: true);
        Assert.True(acknowledged.IsValid, string.Join("; ", acknowledged.Errors));
        Assert.NotEmpty(Assert.IsType<PreparedCamExecution>(acknowledged.Prepared).AcknowledgedWarnings);
    }

    [Fact]
    public void PlannerLimitsRemainMandatoryForCamExecution()
    {
        var (project, paths, verification) = VerifiedFixture();
        var result = CamExecutionPipeline.Prepare(project, paths, verification,
            new ToolpathPosition(10, 20, 10), new MotionPlannerOptions());
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("AXIS_LIMITS_REQUIRED"));
    }

    [Fact]
    public void RejectsMissingExplicitInitialMachinePosition()
    {
        var (project, paths, verification) = VerifiedFixture();
        Assert.False(CamExecutionPipeline.Prepare(project, paths, verification,
            null, Planner()).IsValid);
    }
    [Fact]
    public void PreparedCamProgramLoadsAndExecutesThroughCanonicalProgramExecutionEngine()
    {
        var (project, paths, verification) = VerifiedFixture();
        var prepared = CamExecutionPipeline.Prepare(project, paths, verification,
            new ToolpathPosition(10, 20, 10), Planner());
        Assert.True(prepared.IsValid, string.Join("; ", prepared.Errors));

        var engine = new ProgramExecutionEngine();
        Assert.Equal(ProgramExecutionCommandResult.Accepted,
            engine.Load(Assert.IsType<PreparedCamExecution>(prepared.Prepared).CamProgram.Program));
        Assert.Equal(ProgramExecutionCommandResult.Accepted, engine.CycleStart());
        for (var i = 0; i < 100_000 && engine.Snapshot.State == ProgramExecutionState.Running; i++)
            engine.Advance();

        Assert.Equal(ProgramExecutionState.Completed, engine.Snapshot.State);
        Assert.Equal(30, engine.Snapshot.Position.X, 6);
        Assert.Equal(10, engine.Snapshot.Position.Z, 6);
    }

    [Fact]
    public void InchProjectSafeZIsComparedInMachineMillimeters()
    {
        var (project, paths, _) = VerifiedFixture();
        project.Units = "inch";
        var verification = ToolpathSimulator.Simulate(project, paths, new ToolpathSimulationOptions
        {
            RapidRate = 3000, MaximumInterpolationStep = 1,
            XLimits = new SimulationAxisLimits(0, 100),
            YLimits = new SimulationAxisLimits(0, 80),
            ZLimits = new SimulationAxisLimits(-20, 20),
            ALimits = new SimulationAxisLimits(-180, 180),
            HolderDiameter = 12, HolderLength = 20, ToolStickout = 12
        });
        var planner = new MotionPlannerOptions
        {
            AxisLimits = new Dictionary<MotionAxis, AxisKinematicLimits>
            {
                [MotionAxis.X] = new(1000, 5000, 50000, 0, 2540),
                [MotionAxis.Y] = new(1000, 5000, 50000, 0, 2032),
                [MotionAxis.Z] = new(1000, 5000, 50000, -508, 508)
            }
        };
        var accepted = CamExecutionPipeline.Prepare(project, paths, verification,
            new ToolpathPosition(254, 508, 254), planner);
        Assert.True(accepted.IsValid, string.Join("; ", accepted.Errors));
        Assert.Equal(508, Assert.IsType<PreparedCamExecution>(accepted.Prepared)
            .CamProgram.Program.Moves[0].End.X, 6);
    }

    [Fact]
    public void RejectsOperationTransitionWithoutSafeZBoundary()
    {
        var (project, paths, _) = VerifiedFixture();
        var secondId = Guid.NewGuid();
        var invalidSecond = new GeneratedOperationToolpath(secondId, "Unsafe second operation", new[]
        {
            new ToolpathMove(ToolpathMoveKind.Rapid, new ToolpathPosition(40, 20, 5), 100),
            new ToolpathMove(ToolpathMoveKind.Retract, new ToolpathPosition(40, 20, 5), 80)
        });
        var secondTool = new ProjectTool
        {
            Name = "Second tool", Type = "EndMill", Diameter = 6, Flutes = 2,
            CuttingLength = 10, FeedRate = 120, PlungeRate = 60,
            MaxStepDown = 2, MaxStepOver = 3
        };
        var secondOperation = new ProjectOperation
        {
            Id = secondId, Name = "Unsafe second operation", Type = "Profile",
            ToolId = secondTool.Id, Order = 2, Depth = 2, StepDown = 1, StepOver = 2
        };
        secondOperation.Parameters["ShapeIndex"] = 0;
        project.Tools.Add(secondTool);
        project.Operations.Add(secondOperation);
        var allPaths = paths.Concat(new[] { invalidSecond }).ToArray();
        var verification = ToolpathSimulator.Simulate(project, allPaths, new ToolpathSimulationOptions
        {
            RapidRate = 3000, MaximumInterpolationStep = 1,
            XLimits = new SimulationAxisLimits(0, 100),
            YLimits = new SimulationAxisLimits(0, 80),
            ZLimits = new SimulationAxisLimits(-20, 20),
            ALimits = new SimulationAxisLimits(-180, 180),
            HolderDiameter = 12, HolderLength = 20, ToolStickout = 12
        });
        Assert.False(CamExecutionPipeline.Prepare(project, allPaths, verification,
            new ToolpathPosition(10, 20, 10), Planner()).IsValid);
    }

}
