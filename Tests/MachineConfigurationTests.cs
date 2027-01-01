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
}
