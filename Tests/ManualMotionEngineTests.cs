using JandaliCnc4Axis.Core.Cam;
using JandaliCnc4Axis.Core.Machine;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class ManualMotionEngineTests
{
    private static MotionPlannerOptions Planner(bool fourAxis = true) => new()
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

    private static ManualMotionEngine Engine(MotionPlannerOptions? options = null,
        MachineConfiguration? configuration = null) =>
        new(new MachineSimulationCoordinator(configuration ?? new MachineConfiguration(),
            new VirtualIoRegistry(), new ProgramExecutionEngine()),
            options ?? Planner(), new ToolpathPosition(0, 0, 0, 0));

    [Fact]
    public void IncrementalJogUsesPlannerSamplesAndReleasesOwnerAtEndpoint()
    {
        var engine = Engine();
        Assert.Equal(ManualMotionCommandResult.Accepted,
            engine.StartJogIncrement(MotionAxis.X, 5, 300));
        Assert.True(engine.Snapshot.Active);
        Assert.Equal(SimulationMotionOwner.Jog, engine.Snapshot.Owner);

        var result = ManualMotionCommandResult.Accepted;
        for (var i = 0; i < 10000 && result == ManualMotionCommandResult.Accepted; i++)
            result = engine.Advance();

        Assert.Equal(ManualMotionCommandResult.Completed, result);
        Assert.False(engine.Snapshot.Active);
        Assert.Equal(SimulationMotionOwner.None, engine.Snapshot.Owner);
        Assert.Equal(5, engine.Snapshot.Position.X, 8);
    }

    [Fact]
    public void RejectsInvalidValuesAndMissingPlannerLimitsWithoutClaimingOwner()
    {
        var engine = Engine(new MotionPlannerOptions());
        Assert.Equal(ManualMotionCommandResult.RejectedInvalidRequest,
            engine.StartJogIncrement(MotionAxis.X, double.NaN, 100));
        Assert.Equal(ManualMotionCommandResult.RejectedInvalidRequest,
            engine.StartJogIncrement(MotionAxis.X, 1, 0));
        Assert.Equal(ManualMotionCommandResult.RejectedPlanner,
            engine.StartJogIncrement(MotionAxis.X, 1, 100));
        Assert.Equal(SimulationMotionOwner.None, engine.Snapshot.Owner);
    }

    [Fact]
    public void PlannerSoftLimitsRejectOutOfRangeJogTarget()
    {
        var engine = Engine();
        Assert.Equal(ManualMotionCommandResult.RejectedPlanner,
            engine.StartJogIncrement(MotionAxis.X, 21, 300));
        Assert.False(engine.Snapshot.Active);
        Assert.Equal(SimulationMotionOwner.None, engine.Snapshot.Owner);
    }

    [Fact]
    public void MpgRequiresDeadmanBoundedDetentsAndSupportedIncrement()
    {
        var engine = Engine();
        Assert.Equal(ManualMotionCommandResult.RejectedInvalidRequest,
            engine.StartMpgDetents(MotionAxis.X, 1, 0.1, 300, false));
        Assert.Equal(ManualMotionCommandResult.RejectedInvalidRequest,
            engine.StartMpgDetents(MotionAxis.X, 1, 0.2, 300, true));
        Assert.Equal(ManualMotionCommandResult.RejectedInvalidRequest,
            engine.StartMpgDetents(MotionAxis.X, 1001, 0.01, 300, true));
        Assert.Equal(ManualMotionCommandResult.Accepted,
            engine.StartMpgDetents(MotionAxis.X, 5, 0.1, 300, true));
        Assert.Equal(SimulationMotionOwner.Mpg, engine.Snapshot.Owner);
    }

    [Fact]
    public void MpgAIncrementUsesDegreesAndRequiresFourAxisPlannerConfiguration()
    {
        var fourAxisConfig = new MachineConfiguration
        {
            AxisMode = MachineAxisMode.FourAxis,
            Axes = new[]
            {
                new AxisMachineConfiguration { Axis = MachineAxis.X },
                new AxisMachineConfiguration { Axis = MachineAxis.Y },
                new AxisMachineConfiguration { Axis = MachineAxis.Z },
                new AxisMachineConfiguration { Axis = MachineAxis.A, Enabled = true }
            }
        };
        var engine = Engine(configuration: fourAxisConfig);
        Assert.Equal(ManualMotionCommandResult.Accepted,
            engine.StartMpgDetents(MotionAxis.A, 10, 0.1, 300, true));
        var result = ManualMotionCommandResult.Accepted;
        for (var i = 0; i < 10000 && result == ManualMotionCommandResult.Accepted; i++)
            result = engine.Advance();
        Assert.Equal(ManualMotionCommandResult.Completed, result);
        Assert.Equal(1, engine.Snapshot.Position.A ?? 0, 8);

        var threeAxis = Engine(Planner(fourAxis: false));
        Assert.Equal(ManualMotionCommandResult.RejectedUnsafe,
            threeAxis.StartMpgDetents(MotionAxis.A, 1, 1, 300, true));
    }

    [Fact]
    public void StopIsImmediateNonResumableAndReleasesManualOwner()
    {
        var engine = Engine();
        Assert.Equal(ManualMotionCommandResult.Accepted,
            engine.StartJogIncrement(MotionAxis.Y, 5, 300));
        Assert.Equal(ManualMotionCommandResult.Stopped, engine.Stop());
        Assert.False(engine.Snapshot.Active);
        Assert.Equal(SimulationMotionOwner.None, engine.Snapshot.Owner);
        Assert.Equal(ManualMotionCommandResult.Idle, engine.Advance());
    }

    [Fact]
    public void DisabledAxisIsRejectedByMachineConfigurationEvenIfPlannerAllowsIt()
    {
        var engine = Engine();
        Assert.Equal(ManualMotionCommandResult.RejectedUnsafe,
            engine.StartMpgDetents(MotionAxis.A, 1, 1, 300, true));
        Assert.Equal(SimulationMotionOwner.None, engine.Snapshot.Owner);
    }

    [Fact]
    public void ActiveVirtualLimitStopsManualMotionBeforeAnotherSample()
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
        var coordinator = new MachineSimulationCoordinator(config,
            new VirtualIoRegistry(), new ProgramExecutionEngine());
        var engine = new ManualMotionEngine(coordinator, Planner(), new ToolpathPosition(0, 0, 0));
        Assert.Equal(ManualMotionCommandResult.Accepted,
            engine.StartJogIncrement(MotionAxis.X, 5, 300));
        coordinator.SetVirtualInput("V1", 1, true);
        Assert.Equal(ManualMotionCommandResult.RejectedUnsafe, engine.Advance());
        Assert.False(engine.Snapshot.Active);
        Assert.Equal(SimulationMotionOwner.Faulted, coordinator.Ownership.Owner);
        Assert.Equal(0, engine.Snapshot.Position.X, 8);
    }

    [Fact]
    public void ContinuousJogRepeatsPlannedSegmentsUntilReleaseThenStopsAtRest()
    {
        var engine = Engine();
        Assert.Equal(ManualMotionCommandResult.Accepted,
            engine.StartJogContinuous(MotionAxis.X, 1, 200, 0.1));
        var result = ManualMotionCommandResult.Accepted;
        for (var i = 0; i < 1000 && engine.Snapshot.Position.X < 0.3; i++)
            result = engine.Advance();
        Assert.True(engine.Snapshot.Position.X >= 0.2);
        Assert.True(engine.Snapshot.Active);
        Assert.Equal(ManualMotionCommandResult.Accepted, engine.RequestContinuousJogStop());
        result = ManualMotionCommandResult.Accepted;
        for (var i = 0; i < 1000 && result == ManualMotionCommandResult.Accepted; i++)
            result = engine.Advance();
        Assert.Equal(ManualMotionCommandResult.Stopped, result);
        Assert.False(engine.Snapshot.Active);
        Assert.Equal(SimulationMotionOwner.None, engine.Snapshot.Owner);
    }

    [Fact]
    public void ContinuousJogStopsAtConfiguredTravelBoundary()
    {
        var config = new MachineConfiguration
        {
            Axes = new[]
            {
                new AxisMachineConfiguration { Axis = MachineAxis.X, TravelMinimum = -1, TravelMaximum = 0.25 },
                new AxisMachineConfiguration { Axis = MachineAxis.Y },
                new AxisMachineConfiguration { Axis = MachineAxis.Z },
                new AxisMachineConfiguration { Axis = MachineAxis.A, Enabled = false }
            }
        };
        var coordinator = new MachineSimulationCoordinator(config,
            new VirtualIoRegistry(), new ProgramExecutionEngine());
        var engine = new ManualMotionEngine(coordinator, Planner(), new ToolpathPosition(0, 0, 0));
        Assert.Equal(ManualMotionCommandResult.Accepted,
            engine.StartJogContinuous(MotionAxis.X, 1, 200, 0.1));
        var result = ManualMotionCommandResult.Accepted;
        for (var i = 0; i < 5000 && result == ManualMotionCommandResult.Accepted; i++)
            result = engine.Advance();
        Assert.Equal(ManualMotionCommandResult.Stopped, result);
        Assert.InRange(engine.Snapshot.Position.X, 0.2, 0.25);
        Assert.False(engine.Snapshot.Active);
    }

    [Fact]
    public void DisablingMpgDeadmanOrLosingFocusStopsTheActiveSimulation()
    {
        var mpg = Engine();
        Assert.Equal(ManualMotionCommandResult.Accepted,
            mpg.StartMpgDetents(MotionAxis.X, 10, 0.1, 300, true));
        Assert.Equal(ManualMotionCommandResult.Stopped, mpg.DisableMpgDeadman());
        Assert.False(mpg.Snapshot.Active);
        Assert.Equal(SimulationMotionOwner.None, mpg.Snapshot.Owner);

        var jog = Engine();
        Assert.Equal(ManualMotionCommandResult.Accepted,
            jog.StartJogIncrement(MotionAxis.Y, 2, 200));
        Assert.Equal(ManualMotionCommandResult.Stopped, jog.OnFocusLost());
        Assert.False(jog.Snapshot.Active);
    }

    [Fact]
    public void ProgramOwnershipPreventsManualJogFromStarting()
    {
        var coordinator = new MachineSimulationCoordinator(new MachineConfiguration(),
            new VirtualIoRegistry(), new ProgramExecutionEngine());
        var engine = new ManualMotionEngine(coordinator, Planner(), new ToolpathPosition(0, 0, 0));
        Assert.Equal(MotionOwnershipResult.Acquired,
            coordinator.TryAcquireManualMotion(SimulationMotionOwner.Mdi));
        Assert.Equal(ManualMotionCommandResult.Busy,
            engine.StartJogIncrement(MotionAxis.X, 1, 100));
        Assert.Equal(SimulationMotionOwner.Mdi, coordinator.Ownership.Owner);
    }
}
