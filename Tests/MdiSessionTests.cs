using JandaliCnc4Axis.Core.Cam;
using JandaliCnc4Axis.Core.Machine;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class MdiSessionTests
{
    private static MotionPlannerOptions Planner(bool fourAxis = false) => new()
    {
        AxisLimits = new Dictionary<MotionAxis, AxisKinematicLimits>
        {
            [MotionAxis.X] = new(100, 200, 1000, -20, 20),
            [MotionAxis.Y] = new(100, 200, 1000, -20, 20),
            [MotionAxis.Z] = new(50, 100, 500, -10, 10),
            [MotionAxis.A] = new(90, 180, 720, -360, 360)
        },
        FourAxisEnabled = fourAxis,
        AAxisEnabled = fourAxis,
        SamplePeriodSeconds = 0.01
    };

    private static (MdiSession Mdi, ManualMotionEngine Motion, MachineSimulationCoordinator Coordinator) Create(
        MotionPlannerOptions? planner = null, ToolpathPosition? initial = null,
        UnifiedGCodeOptions? interpreterOptions = null)
    {
        var position = initial ?? new ToolpathPosition(0, 0, 0);
        var coordinator = new MachineSimulationCoordinator(new MachineConfiguration(),
            new VirtualIoRegistry(), new ProgramExecutionEngine());
        var motion = new ManualMotionEngine(coordinator, planner ?? Planner(), position);
        var mdi = new MdiSession(coordinator, motion, planner ?? Planner(),
            interpreterOptions ?? new UnifiedGCodeOptions(), position);
        return (mdi, motion, coordinator);
    }

    private static void Complete(MdiSession mdi)
    {
        var result = ManualMotionCommandResult.Accepted;
        for (var i = 0; i < 20000 && result == ManualMotionCommandResult.Accepted; i++)
            result = mdi.Advance();
        Assert.Equal(ManualMotionCommandResult.Completed, result);
    }

    [Fact]
    public void ModalOnlyCommandsPersistAcrossSubmissions()
    {
        var (mdi, _, _) = Create();
        Assert.Equal(MdiCommandStatus.CompletedModalOnly, mdi.Submit("G21").Status);
        Assert.False(mdi.ModalState.Inches);
        Assert.Equal(MdiCommandStatus.CompletedModalOnly, mdi.Submit("G91").Status);
        Assert.False(mdi.ModalState.Absolute);
        Assert.Equal(MdiCommandStatus.CompletedModalOnly, mdi.Submit("G17").Status);
        Assert.Equal(17, mdi.ModalState.Plane);
    }

    [Fact]
    public void IncrementalMotionUsesPersistedModalStateAndPlanner()
    {
        var (mdi, motion, _) = Create();
        Assert.Equal(MdiCommandStatus.CompletedModalOnly, mdi.Submit("G21").Status);
        Assert.Equal(MdiCommandStatus.CompletedModalOnly, mdi.Submit("G90").Status);
        Assert.Equal(MdiCommandStatus.Accepted, mdi.Submit("G1 X5 F300").Status);
        Assert.Equal(SimulationMotionOwner.Mdi, motion.Snapshot.Owner);
        Complete(mdi);
        Assert.Equal(5, mdi.MachinePosition.X, 8);

        Assert.Equal(MdiCommandStatus.Accepted, mdi.Submit("X7").Status);
        Complete(mdi);
        Assert.Equal(7, mdi.MachinePosition.X, 8);
    }

    [Fact]
    public void InitialMdiWorkPositionAccountsForConfiguredG54Offset()
    {
        var options = new UnifiedGCodeOptions
        {
            WorkOffsets = new Dictionary<int, GCodeOffset> { [54] = new(10, 0, 0) }
        };
        var (mdi, _, _) = Create(initial: new ToolpathPosition(10, 0, 0), interpreterOptions: options);
        Assert.Equal(MdiCommandStatus.CompletedModalOnly, mdi.Submit("G90").Status);
        Assert.Equal(MdiCommandStatus.Accepted, mdi.Submit("G1 X5 F300").Status);
        Complete(mdi);
        Assert.Equal(15, mdi.MachinePosition.X, 8);
    }

    [Fact]
    public void RelativeModeIsPreservedAcrossMdiBlocks()
    {
        var (mdi, _, _) = Create();
        Assert.Equal(MdiCommandStatus.CompletedModalOnly, mdi.Submit("G91").Status);
        Assert.Equal(MdiCommandStatus.Accepted, mdi.Submit("G1 X2 F120").Status);
        Complete(mdi);
        Assert.Equal(MdiCommandStatus.Accepted, mdi.Submit("X3").Status);
        Complete(mdi);
        Assert.Equal(5, mdi.MachinePosition.X, 8);
    }

    [Theory]
    [InlineData("M3")]
    [InlineData("G92 X0")]
    [InlineData("G43 H1")]
    [InlineData("G2 X2 I1 J0")]
    [InlineData("G1 X1 S100")]
    [InlineData("G53 G0 X0")]
    public void UnsafeOrUnsupportedCommandsAreRejectedWithoutChangingModalState(string command)
    {
        var (mdi, _, _) = Create();
        var before = mdi.ModalState;
        Assert.Equal(MdiCommandStatus.RejectedUnsupported, mdi.Submit(command).Status);
        Assert.Equal(before, mdi.ModalState);
    }

    [Fact]
    public void MultipleLinesAndEmptyCommandsAreRejected()
    {
        var (mdi, _, _) = Create();
        Assert.Equal(MdiCommandStatus.RejectedSyntax, mdi.Submit("G1 X1\nG1 X2").Status);
        Assert.Equal(MdiCommandStatus.RejectedSyntax, mdi.Submit(" ").Status);
    }

    [Fact]
    public void StopReconcilesRelativeWorkPositionBeforeNextMdiBlock()
    {
        var (mdi, _, _) = Create();
        Assert.Equal(MdiCommandStatus.CompletedModalOnly, mdi.Submit("G91").Status);
        Assert.Equal(MdiCommandStatus.Accepted, mdi.Submit("G1 X10 F300").Status);
        Assert.Equal(ManualMotionCommandResult.Accepted, mdi.Advance());
        Assert.Equal(ManualMotionCommandResult.Stopped, mdi.Stop());
        var stoppedAt = mdi.MachinePosition.X;
        Assert.Equal(MdiCommandStatus.Accepted, mdi.Submit("X1").Status);
        Complete(mdi);
        Assert.Equal(stoppedAt + 1, mdi.MachinePosition.X, 8);
    }

    [Fact]
    public void PlannerFailureDoesNotCommitModalStateOrAcquireMdiOwnership()
    {
        var (mdi, motion, _) = Create(new MotionPlannerOptions());
        var before = mdi.ModalState;
        Assert.Equal(MdiCommandStatus.RejectedPlanner, mdi.Submit("G1 X5 F300").Status);
        Assert.Equal(before, mdi.ModalState);
        Assert.Equal(SimulationMotionOwner.None, motion.Snapshot.Owner);
    }

    [Fact]
    public void ExistingJogOwnershipRejectsMdiTransaction()
    {
        var (mdi, motion, coordinator) = Create();
        Assert.Equal(ManualMotionCommandResult.Accepted,
            motion.StartJogIncrement(MotionAxis.X, 1, 200));
        var before = mdi.ModalState;
        Assert.Equal(MdiCommandStatus.Busy, mdi.Submit("G91").Status);
        Assert.Equal(before, mdi.ModalState);
        Assert.Equal(SimulationMotionOwner.Jog, coordinator.Ownership.Owner);
    }
}
