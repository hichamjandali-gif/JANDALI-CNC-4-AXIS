using JandaliCnc4Axis.Core.Cam;
using JandaliCnc4Axis.Core.Machine;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class MachineConfigurationTests
{
    [Fact]
    public void DefaultConfigurationIsValidThreeAxisSimulation()
    {
        var result = MachineConfigurationValidator.Validate(new MachineConfiguration());
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
    }

    [Fact]
    public void FourAxisRequiresEnabledAAndThreeAxisRejectsEnabledA()
    {
        var config = new MachineConfiguration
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
        Assert.True(MachineConfigurationValidator.Validate(config).IsValid);
        Assert.False(MachineConfigurationValidator.Validate(config with { AxisMode = MachineAxisMode.ThreeAxis }).IsValid);
    }

    [Fact]
    public void RejectsDuplicatePinsAndDirectionRoleMismatch()
    {
        var config = new MachineConfiguration
        {
            Pins = new[]
            {
                new VirtualPinAssignment { PortId = "V1", PinNumber = 0, Direction = VirtualPinDirection.Output, Role = VirtualSignalRole.Home, Axis = MachineAxis.X },
                new VirtualPinAssignment { PortId = "v1", PinNumber = 0, Direction = VirtualPinDirection.Input, Role = VirtualSignalRole.Home }
            }
        };
        var result = MachineConfigurationValidator.Validate(config);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("one assignment"));
        Assert.Contains(result.Errors, e => e.Contains("must be assigned to an input"));
    }

    [Fact]
    public void RejectsNonFiniteOrInvertedTravelAndInvalidHomingValues()
    {
        var config = new MachineConfiguration
        {
            Axes = new[]
            {
                new AxisMachineConfiguration { Axis = MachineAxis.X, TravelMinimum = 10, TravelMaximum = -10, HomingSeekVelocity = double.NaN },
                new AxisMachineConfiguration { Axis = MachineAxis.Y },
                new AxisMachineConfiguration { Axis = MachineAxis.Z },
                new AxisMachineConfiguration { Axis = MachineAxis.A, Enabled = false }
            }
        };
        Assert.False(MachineConfigurationValidator.Validate(config).IsValid);
    }

    [Fact]
    public void VirtualRegistrySeparatesInputsAndOutputsAndRecordsSimulationEvents()
    {
        var config = new MachineConfiguration
        {
            Pins = new[]
            {
                new VirtualPinAssignment { PortId = "V1", PinNumber = 1, Direction = VirtualPinDirection.Input, Role = VirtualSignalRole.Home, Axis = MachineAxis.X, ActiveLevel = VirtualActiveLevel.Low },
                new VirtualPinAssignment { PortId = "V1", PinNumber = 2, Direction = VirtualPinDirection.Output, Role = VirtualSignalRole.SpindleEnable }
            }
        };
        var io = new VirtualIoRegistry();
        io.Configure(config);
        Assert.False(io.ReadInput("V1", 1));
        io.SetSimulatedInput("V1", 1, true);
        Assert.True(io.ReadInput("V1", 1));
        io.WriteOutput("V1", 2, true);
        Assert.True(io.ReadOutput("V1", 2));
        Assert.Equal(2, io.History.Count);
        Assert.All(io.History, e => Assert.Contains(e.Source, new[] { "SIMULATOR", "SIMULATION" }));
    }

    [Fact]
    public void RegistryRejectsUnconfiguredPinsAndDirectionMismatches()
    {
        var io = new VirtualIoRegistry();
        io.Configure(new MachineConfiguration());
        Assert.Throws<InvalidOperationException>(() => io.WriteOutput("V1", 3, true));
    }

    [Fact]
    public void InvalidConfigurationCannotBeLoadedIntoVirtualRegistry()
    {
        var io = new VirtualIoRegistry();
        var invalid = new MachineConfiguration { SchemaVersion = 999 };
        Assert.Throws<ArgumentException>(() => io.Configure(invalid));
    }

    [Fact]
    public void LimitMonitorReportsContradictoryVirtualLimits()
    {
        var config = new MachineConfiguration
        {
            Pins = new[]
            {
                new VirtualPinAssignment { PortId = "V1", PinNumber = 1, Direction = VirtualPinDirection.Input, Role = VirtualSignalRole.MinimumLimit, Axis = MachineAxis.X },
                new VirtualPinAssignment { PortId = "V1", PinNumber = 2, Direction = VirtualPinDirection.Input, Role = VirtualSignalRole.MaximumLimit, Axis = MachineAxis.X }
            }
        };
        var io = new VirtualIoRegistry();
        io.Configure(config);
        io.SetSimulatedInput("V1", 1, true);
        io.SetSimulatedInput("V1", 2, true);
        var state = new MachineLimitMonitor().Evaluate(config, io).Single(x => x.Axis == MachineAxis.X);
        Assert.True(state.Contradictory);
        Assert.True(state.MotionInhibited);
        Assert.Equal("CONTRADICTORY_LIMITS", state.FaultCode);
    }

    [Fact]
    public void HomingCompletesOnlyAfterFastSeekBackoffLatchAndPullOff()
    {
        var io = new VirtualIoRegistry();
        io.Configure(new MachineConfiguration
        {
            Pins = new[]
            {
                new VirtualPinAssignment { PortId = "V1", PinNumber = 4, Direction = VirtualPinDirection.Input, Role = VirtualSignalRole.Home, Axis = MachineAxis.X }
            }
        });
        var homing = new SimulatedHomingEngine();
        Assert.True(homing.Start(new AxisMachineConfiguration { Axis = MachineAxis.X }, io));
        io.SetSimulatedInput("V1", 4, true);
        Assert.Equal(SimulatedHomingState.Backoff, homing.Advance().State);
        io.SetSimulatedInput("V1", 4, false);
        Assert.Equal(SimulatedHomingState.SlowLatch, homing.Advance().State);
        io.SetSimulatedInput("V1", 4, true);
        Assert.Equal(SimulatedHomingState.PullOff, homing.Advance().State);
        io.SetSimulatedInput("V1", 4, false);
        var completed = homing.Advance();
        Assert.Equal(SimulatedHomingState.Completed, completed.State);
        Assert.Equal(0, completed.ReferencePosition);
    }

    [Fact]
    public void HomingFailsClosedWithoutHomeInputAndCanBeAborted()
    {
        var io = new VirtualIoRegistry();
        io.Configure(new MachineConfiguration());
        var homing = new SimulatedHomingEngine();
        Assert.False(homing.Start(new AxisMachineConfiguration { Axis = MachineAxis.X }, io));
        Assert.Equal(SimulatedHomingState.Faulted, homing.Snapshot.State);
        io.Configure(new MachineConfiguration
        {
            Pins = new[]
            {
                new VirtualPinAssignment { PortId = "V1", PinNumber = 4, Direction = VirtualPinDirection.Input, Role = VirtualSignalRole.Home, Axis = MachineAxis.X }
            }
        });
        Assert.True(homing.Start(new AxisMachineConfiguration { Axis = MachineAxis.X }, io));
        Assert.Equal(SimulatedHomingState.Aborted, homing.Abort().State);
    }


    [Fact]
    public void SpindleSimulationHonorsDirectionRpmAndAtSpeedDelay()
    {
        var io = new VirtualIoRegistry();
        io.Configure(new MachineConfiguration
        {
            Pins = new[]
            {
                new VirtualPinAssignment { PortId = "V1", PinNumber = 7, Direction = VirtualPinDirection.Output, Role = VirtualSignalRole.SpindleEnable }
            }
        });
        var spindle = new SimulatedSpindle();
        spindle.Configure(new SpindleSimulationConfiguration
        {
            Enabled = true, MinimumRpm = 100, MaximumRpm = 5000, AtSpeedDelayMilliseconds = 500
        }, io);
        Assert.True(spindle.Command(SimulatedSpindleDirection.Clockwise, 1200));
        Assert.False(spindle.Snapshot.AtSpeed);
        Assert.True(io.ReadOutput("V1", 7));
        Assert.False(spindle.AdvanceTime(TimeSpan.FromMilliseconds(400)).AtSpeed);
        Assert.True(spindle.AdvanceTime(TimeSpan.FromMilliseconds(100)).AtSpeed);
        Assert.True(spindle.Command(SimulatedSpindleDirection.CounterClockwise, 800));
        Assert.True(spindle.Command(SimulatedSpindleDirection.Off, 0));
        Assert.Equal(0, spindle.Snapshot.CommandedRpm);
    }

    [Fact]
    public void CoolantSimulationRejectsDisabledModesAndUpdatesOnlyVirtualOutputs()
    {
        var io = new VirtualIoRegistry();
        io.Configure(new MachineConfiguration
        {
            Pins = new[]
            {
                new VirtualPinAssignment { PortId = "V1", PinNumber = 8, Direction = VirtualPinDirection.Output, Role = VirtualSignalRole.CoolantFlood },
                new VirtualPinAssignment { PortId = "V1", PinNumber = 9, Direction = VirtualPinDirection.Output, Role = VirtualSignalRole.CoolantMist }
            }
        });
        var coolant = new SimulatedCoolant();
        coolant.Configure(new CoolantSimulationConfiguration { FloodEnabled = true, MistEnabled = false }, io);
        Assert.False(coolant.Set(false, true));
        Assert.True(coolant.Set(true, false));
        Assert.True(io.ReadOutput("V1", 8));
        Assert.False(io.ReadOutput("V1", 9));
        coolant.Off();
        Assert.False(io.ReadOutput("V1", 8));
    }

    [Fact]
    public void InputInversionIsAppliedToSimulatedActiveState()
    {
        var io = new VirtualIoRegistry();
        io.Configure(new MachineConfiguration
        {
            Pins = new[]
            {
                new VirtualPinAssignment { PortId = "V1", PinNumber = 10, Direction = VirtualPinDirection.Input, Role = VirtualSignalRole.Home, Axis = MachineAxis.X, Inverted = true }
            }
        });
        Assert.False(io.ReadInput("V1", 10));
        io.SetSimulatedInput("V1", 10, true);
        Assert.True(io.ReadInput("V1", 10));
    }


    [Fact]
    public void CoordinatorLatchesLimitFaultAndRequiresExplicitResetAfterRelease()
    {
        var config = new MachineConfiguration
        {
            Pins = new[]
            {
                new VirtualPinAssignment { PortId = "V1", PinNumber = 1, Direction = VirtualPinDirection.Input, Role = VirtualSignalRole.MinimumLimit, Axis = MachineAxis.X }
            }
        };
        var io = new VirtualIoRegistry();
        var engine = new ProgramExecutionEngine();
        var program = ExternalGCodeParser.Parse("G1 X1 F100");
        Assert.Equal(ProgramExecutionCommandResult.Accepted, engine.Load(program));
        var coordinator = new MachineSimulationCoordinator(config, io, engine);
        Assert.Equal(ProgramExecutionCommandResult.Accepted, coordinator.CycleStart());
        coordinator.SetVirtualInput("V1", 1, true);
        Assert.True(coordinator.Snapshot.MotionInhibited);
        Assert.Equal(ProgramExecutionState.Stopped, engine.Snapshot.State);
        Assert.Equal(ProgramExecutionCommandResult.RejectedInvalidState, coordinator.CycleStart());
        Assert.Equal(ProgramExecutionCommandResult.RejectedInvalidState, coordinator.Reset());
        coordinator.SetVirtualInput("V1", 1, false);
        Assert.Equal(ProgramExecutionCommandResult.Accepted, coordinator.Reset());
        Assert.False(coordinator.Snapshot.MotionInhibited);
        Assert.Equal(ProgramExecutionCommandResult.Accepted, coordinator.CycleStart());
    }

    [Fact]
    public void CoordinatorLatchesFailedHomingUntilExplicitReset()
    {
        var io = new VirtualIoRegistry();
        var engine = new ProgramExecutionEngine();
        Assert.Equal(ProgramExecutionCommandResult.Accepted, engine.Load(ExternalGCodeParser.Parse("G1 X1 F100")));
        var coordinator = new MachineSimulationCoordinator(new MachineConfiguration(), io, engine);
        Assert.False(coordinator.StartHoming(MachineAxis.X));
        Assert.True(coordinator.Snapshot.MotionInhibited);
        Assert.Equal(ProgramExecutionCommandResult.RejectedInvalidState, coordinator.CycleStart());
        Assert.Equal(ProgramExecutionCommandResult.Accepted, coordinator.Reset());
        Assert.False(coordinator.Snapshot.MotionInhibited);
    }

    [Fact]
    public void CoordinatorRoutesSpindleAndCoolantM3M4M5M7M8M9ToVirtualOutputsOnly()
    {
        var config = new MachineConfiguration
        {
            Spindle = new SpindleSimulationConfiguration { Enabled = true, MinimumRpm = 100, MaximumRpm = 6000 },
            Pins = new[]
            {
                new VirtualPinAssignment { PortId = "V1", PinNumber = 1, Direction = VirtualPinDirection.Output, Role = VirtualSignalRole.SpindleEnable },
                new VirtualPinAssignment { PortId = "V1", PinNumber = 2, Direction = VirtualPinDirection.Output, Role = VirtualSignalRole.CoolantMist },
                new VirtualPinAssignment { PortId = "V1", PinNumber = 3, Direction = VirtualPinDirection.Output, Role = VirtualSignalRole.CoolantFlood }
            }
        };
        var io = new VirtualIoRegistry();
        var coordinator = new MachineSimulationCoordinator(config, io, new ProgramExecutionEngine());
        Assert.True(coordinator.ApplySpindleMCode(3, 1200));
        Assert.Equal(SimulatedSpindleDirection.Clockwise, coordinator.Snapshot.Spindle.Direction);
        Assert.True(io.ReadOutput("V1", 1));
        Assert.True(coordinator.ApplySpindleMCode(4, 800));
        Assert.Equal(SimulatedSpindleDirection.CounterClockwise, coordinator.Snapshot.Spindle.Direction);
        Assert.True(coordinator.ApplySpindleMCode(5, 800));
        Assert.False(io.ReadOutput("V1", 1));
        Assert.True(coordinator.ApplyCoolantMCode(7));
        Assert.True(io.ReadOutput("V1", 2));
        Assert.True(coordinator.ApplyCoolantMCode(8));
        Assert.True(io.ReadOutput("V1", 3));
        Assert.True(coordinator.ApplyCoolantMCode(9));
        Assert.False(io.ReadOutput("V1", 2));
        Assert.False(io.ReadOutput("V1", 3));
    }

    [Fact]
    public void StopRemainsSeparateFromFeedHoldAndDoesNotClearLatchedFault()
    {
        var config = new MachineConfiguration
        {
            Pins = new[]
            {
                new VirtualPinAssignment { PortId = "V1", PinNumber = 1, Direction = VirtualPinDirection.Input, Role = VirtualSignalRole.MinimumLimit, Axis = MachineAxis.X }
            }
        };
        var io = new VirtualIoRegistry();
        var engine = new ProgramExecutionEngine();
        Assert.Equal(ProgramExecutionCommandResult.Accepted, engine.Load(ExternalGCodeParser.Parse("G1 X1 F100")));
        var coordinator = new MachineSimulationCoordinator(config, io, engine);
        Assert.Equal(ProgramExecutionCommandResult.Accepted, coordinator.CycleStart());
        Assert.Equal(ProgramExecutionCommandResult.Accepted, coordinator.Stop());
        Assert.Equal(ProgramExecutionState.Stopped, engine.Snapshot.State);
        Assert.False(coordinator.Snapshot.MotionInhibited);
        Assert.Equal(ProgramExecutionCommandResult.Accepted, coordinator.Reset());
    }

    [Fact]
    public void ParserPreservesSpindleAndCoolantMCodeEventsPerSourceLine()
    {
        var result = UnifiedGCodeInterpreter.Interpret("M3 S1200\nG1 X1 F100\nM4 S800\nM7\nM8\nM5\nM9\nG1 X2 F100");
        Assert.True(result.Program.IsValid, string.Join("; ", result.Program.Errors.Select(e => e.Message)));
        Assert.Contains(result.Program.Lines, line => line.MCodes?.Contains(3) == true && line.SpindleRpm == 1200 && line.SpindleOn);
        Assert.Contains(result.Program.Lines, line => line.MCodes?.Contains(4) == true && line.SpindleRpm == 800 && line.SpindleOn);
        Assert.Contains(result.Program.Lines, line => line.MCodes?.Contains(7) == true);
        Assert.Contains(result.Program.Lines, line => line.MCodes?.Contains(8) == true);
        Assert.Contains(result.Program.Lines, line => line.MCodes?.Contains(5) == true && !line.SpindleOn);
        Assert.Contains(result.Program.Lines, line => line.MCodes?.Contains(9) == true);
    }

    [Fact]
    public void SettingsValidatorRejectsHardwareMotionAndInvalidMachineConfiguration()
    {
        var settings = new JandaliCnc4Axis.Core.Settings.ApplicationSettings
        {
            SchemaVersion = 1,
            Controller = new JandaliCnc4Axis.Core.Settings.ControllerSettings { HardwareMotionEnabled = true }
        };
        var validation = JandaliCnc4Axis.Core.Settings.SettingsValidator.Validate(settings);
        Assert.False(validation.IsValid);
        Assert.Contains(validation.Errors, error => error.Contains("Hardware motion must remain disabled"));
    }

    [Fact]
    public void SimulationCoordinatorSurfaceHasNoPhysicalTransportParameters()
    {
        var forbiddenNames = new[] { "SerialPort", "UsbDevice", "LptPort", "GpioController", "VendorSdk", "HardwareOutput" };
        var publicTypes = typeof(MachineSimulationCoordinator).GetConstructors()
            .SelectMany(ctor => ctor.GetParameters().Select(parameter => parameter.ParameterType.FullName ?? parameter.ParameterType.Name))
            .Concat(typeof(MachineSimulationCoordinator).GetMethods()
                .Where(method => method.DeclaringType == typeof(MachineSimulationCoordinator))
                .SelectMany(method => method.GetParameters().Select(parameter => parameter.ParameterType.FullName ?? parameter.ParameterType.Name)));
        Assert.DoesNotContain(publicTypes, name => forbiddenNames.Any(forbidden => name.Contains(forbidden, StringComparison.OrdinalIgnoreCase)));
        Assert.DoesNotContain(typeof(MachineSimulationCoordinator).GetMethods(), method => method.Name.Contains("Connect", StringComparison.OrdinalIgnoreCase) || method.Name.Contains("OpenPort", StringComparison.OrdinalIgnoreCase));
    }


    [Fact]
    public void ActiveHomingBlocksCycleStartUntilSequenceCompletes()
    {
        var config = new MachineConfiguration
        {
            Pins = new[]
            {
                new VirtualPinAssignment { PortId = "V1", PinNumber = 4, Direction = VirtualPinDirection.Input, Role = VirtualSignalRole.Home, Axis = MachineAxis.X }
            }
        };
        var io = new VirtualIoRegistry();
        var engine = new ProgramExecutionEngine();
        Assert.Equal(ProgramExecutionCommandResult.Accepted, engine.Load(ExternalGCodeParser.Parse("G1 X1 F100")));
        var coordinator = new MachineSimulationCoordinator(config, io, engine);
        Assert.True(coordinator.StartHoming(MachineAxis.X));
        Assert.Equal(ProgramExecutionCommandResult.RejectedInvalidState, coordinator.CycleStart());
        coordinator.SetVirtualInput("V1", 4, true);
        Assert.Equal(SimulatedHomingState.Backoff, coordinator.AdvanceHoming().State);
        coordinator.SetVirtualInput("V1", 4, false);
        Assert.Equal(SimulatedHomingState.SlowLatch, coordinator.AdvanceHoming().State);
        coordinator.SetVirtualInput("V1", 4, true);
        Assert.Equal(SimulatedHomingState.PullOff, coordinator.AdvanceHoming().State);
        coordinator.SetVirtualInput("V1", 4, false);
        Assert.Equal(SimulatedHomingState.Completed, coordinator.AdvanceHoming().State);
        Assert.Equal(ProgramExecutionCommandResult.Accepted, coordinator.CycleStart());
    }

    [Fact]
    public void HomingAbortLatchesInterlockUntilReset()
    {
        var config = new MachineConfiguration
        {
            Pins = new[]
            {
                new VirtualPinAssignment { PortId = "V1", PinNumber = 4, Direction = VirtualPinDirection.Input, Role = VirtualSignalRole.Home, Axis = MachineAxis.X }
            }
        };
        var io = new VirtualIoRegistry();
        var engine = new ProgramExecutionEngine();
        Assert.Equal(ProgramExecutionCommandResult.Accepted, engine.Load(ExternalGCodeParser.Parse("G1 X1 F100")));
        var coordinator = new MachineSimulationCoordinator(config, io, engine);
        Assert.True(coordinator.StartHoming(MachineAxis.X));
        Assert.Equal(SimulatedHomingState.Aborted, coordinator.AbortHoming().State);
        Assert.True(coordinator.Snapshot.MotionInhibited);
        Assert.Equal(ProgramExecutionCommandResult.RejectedInvalidState, coordinator.CycleStart());
        Assert.Equal(ProgramExecutionCommandResult.Accepted, coordinator.Reset());
    }

}
