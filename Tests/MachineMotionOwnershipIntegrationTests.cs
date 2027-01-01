using JandaliCnc4Axis.Core.Cam;
using JandaliCnc4Axis.Core.Machine;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class MachineMotionOwnershipIntegrationTests
{
    [Fact]
    public void ProgramOwnsPipelineAcrossFeedHoldAndResumeAndStopReleasesIt()
    {
        var engine = new ProgramExecutionEngine();
        Assert.Equal(ProgramExecutionCommandResult.Accepted,
            engine.Load(ExternalGCodeParser.Parse("G1 X1 F100")));
        var coordinator = new MachineSimulationCoordinator(new MachineConfiguration(),
            new VirtualIoRegistry(), engine);

        Assert.Equal(ProgramExecutionCommandResult.Accepted, coordinator.CycleStart());
        Assert.Equal(SimulationMotionOwner.Program, coordinator.Ownership.Owner);
        Assert.Equal(MotionOwnershipResult.Busy,
            coordinator.TryAcquireManualMotion(SimulationMotionOwner.Jog));

        Assert.Equal(ProgramExecutionCommandResult.Accepted, coordinator.FeedHold());
        Assert.Equal(ProgramExecutionState.HoldPending, engine.Snapshot.State);
        coordinator.AdvanceExecution();
        Assert.Equal(ProgramExecutionState.Held, engine.Snapshot.State);
        Assert.Equal(SimulationMotionOwner.Program, coordinator.Ownership.Owner);
        Assert.Equal(ProgramExecutionCommandResult.Accepted, coordinator.Resume());

        Assert.Equal(ProgramExecutionCommandResult.Accepted, coordinator.Stop());
        Assert.Equal(SimulationMotionOwner.None, coordinator.Ownership.Owner);
        Assert.Equal(MotionOwnershipResult.Acquired,
            coordinator.TryAcquireManualMotion(SimulationMotionOwner.Jog));
    }

    [Fact]
    public void ManualOwnersAreMutuallyExclusiveAndMustReleaseTheirOwnClaim()
    {
        var coordinator = new MachineSimulationCoordinator(new MachineConfiguration(),
            new VirtualIoRegistry(), new ProgramExecutionEngine());

        Assert.Equal(MotionOwnershipResult.Acquired,
            coordinator.TryAcquireManualMotion(SimulationMotionOwner.Mdi));
        Assert.Equal(MotionOwnershipResult.Busy,
            coordinator.TryAcquireManualMotion(SimulationMotionOwner.Mpg));
        Assert.Equal(MotionOwnershipResult.NotOwner,
            coordinator.ReleaseManualMotion(SimulationMotionOwner.Jog));
        Assert.Equal(SimulationMotionOwner.Mdi, coordinator.Ownership.Owner);

        Assert.Equal(MotionOwnershipResult.Released,
            coordinator.ReleaseManualMotion(SimulationMotionOwner.Mdi));
        Assert.Equal(MotionOwnershipResult.Acquired,
            coordinator.TryAcquireManualMotion(SimulationMotionOwner.Mpg));
        Assert.Equal(MotionOwnershipResult.Released,
            coordinator.ReleaseManualMotion(SimulationMotionOwner.Mpg));
    }

    [Fact]
    public void LatchedLimitFaultBlocksAllManualOwnersUntilSafeReset()
    {
        var config = new MachineConfiguration
        {
            Pins = new[]
            {
                new VirtualPinAssignment
                {
                    PortId = "V1", PinNumber = 1,
                    Direction = VirtualPinDirection.Input,
                    Role = VirtualSignalRole.MinimumLimit,
                    Axis = MachineAxis.X
                }
            }
        };
        var io = new VirtualIoRegistry();
        var coordinator = new MachineSimulationCoordinator(config, io, new ProgramExecutionEngine());

        coordinator.SetVirtualInput("V1", 1, true);
        Assert.Equal(SimulationMotionOwner.Faulted, coordinator.Ownership.Owner);
        Assert.Equal(MotionOwnershipResult.Faulted,
            coordinator.TryAcquireManualMotion(SimulationMotionOwner.Jog));

        coordinator.SetVirtualInput("V1", 1, false);
        Assert.Equal(ProgramExecutionCommandResult.Accepted, coordinator.Reset());
        Assert.Equal(SimulationMotionOwner.None, coordinator.Ownership.Owner);
        Assert.Equal(MotionOwnershipResult.Acquired,
            coordinator.TryAcquireManualMotion(SimulationMotionOwner.Jog));
    }

    [Fact]
    public void HomingOwnsPipelineAndPreventsManualMotion()
    {
        var config = new MachineConfiguration
        {
            Pins = new[]
            {
                new VirtualPinAssignment
                {
                    PortId = "V1", PinNumber = 4,
                    Direction = VirtualPinDirection.Input,
                    Role = VirtualSignalRole.Home,
                    Axis = MachineAxis.X
                }
            }
        };
        var coordinator = new MachineSimulationCoordinator(config,
            new VirtualIoRegistry(), new ProgramExecutionEngine());

        Assert.True(coordinator.StartHoming(MachineAxis.X));
        Assert.Equal(SimulationMotionOwner.Homing, coordinator.Ownership.Owner);
        Assert.Equal(MotionOwnershipResult.Busy,
            coordinator.TryAcquireManualMotion(SimulationMotionOwner.Mdi));
        Assert.False(coordinator.MotionPermitted);
    }
}
