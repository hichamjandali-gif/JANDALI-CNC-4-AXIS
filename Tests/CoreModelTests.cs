using JandaliCnc4Axis.Core.Models;
using JandaliCnc4Axis.Core.Settings;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class CoreModelTests
{
    [Fact]
    public void LengthUnitConverter_ConvertsMillimetersAndInches()
    {
        Assert.Equal(1, LengthUnitConverter.Convert(25.4, LengthUnit.Millimeter, LengthUnit.Inch), 8);
        Assert.Equal(25.4, LengthUnitConverter.Convert(1, LengthUnit.Inch, LengthUnit.Millimeter), 8);
    }

    [Fact]
    public void AxisState_RejectsMoveBeyondSoftLimit()
    {
        var axis = new AxisState(AxisId.X, position: 9, minimum: -10, maximum: 10);
        Assert.False(axis.TryMove(2, out var unchanged));
        Assert.Equal(9, unchanged.Position);
    }

    [Fact]
    public void MachineState_EStopBlocksJogUntilReset()
    {
        var machine = MachineState.CreateFourAxisSimulation().SetEmergencyStop(true);
        Assert.False(machine.TryJog(AxisId.X, 1, out _));

        var reset = machine.SetEmergencyStop(false);
        Assert.True(reset.TryJog(AxisId.X, 1, out var moved));
        Assert.Equal(1, moved.Axes[AxisId.X].Position);
    }

    [Fact]
    public void MachineState_NonSimulationModeNeverAllowsJog()
    {
        var machine = new MachineState(
            new[] { new AxisState(AxisId.X) },
            isSimulation: false);

        Assert.False(machine.TryJog(AxisId.X, 1, out _));
    }

    [Fact]
    public void SettingsValidator_AcceptsCurrentSettingsShape()
    {
        var settings = new ApplicationSettings
        {
            SchemaVersion = 1,
            Machine = new MachineSettings
            {
                Units = "mm",
                ActiveAxes = new() { "X", "Y", "Z", "A" },
                PreparedAxes = new() { "X", "Y", "Z", "A", "B" }
            },
            Controller = new ControllerSettings { HardwareMotionEnabled = false },
            Simulation = new SimulationSettings(),
            Safety = new SafetySettings()
        };

        Assert.True(SettingsValidator.Validate(settings).IsValid);
    }

    [Fact]
    public void SettingsValidator_RejectsUnsafeHardwareMotionSetting()
    {
        var settings = new ApplicationSettings
        {
            SchemaVersion = 1,
            Machine = new MachineSettings
            {
                ActiveAxes = new() { "X", "Y", "Z" },
                PreparedAxes = new() { "X", "Y", "Z" }
            },
            Controller = new ControllerSettings { HardwareMotionEnabled = true }
        };

        var result = SettingsValidator.Validate(settings);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("Hardware motion"));
    }
}
