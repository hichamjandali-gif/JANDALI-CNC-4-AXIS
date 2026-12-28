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

    [Fact]
    public void SettingsLoader_LoadsAndValidatesCurrentJsonShape()
    {
        const string json = """
        {
          "schemaVersion": 1,
          "application": { "name": "JANDALI CNC 4 AXIS", "version": "0.1.0", "target": "Windows 10/11" },
          "ui": { "language": "en", "theme": "dark" },
          "machine": { "units": "mm", "activeAxes": ["X", "Y", "Z", "A"], "preparedAxes": ["X", "Y", "Z", "A", "B"] },
          "controller": { "selectedProfile": "GRBL.json", "hardwareMotionEnabled": false },
          "simulation": { "enabled": true, "jogStepMm": 1.0, "softLimitsMm": { "minimum": -1000.0, "maximum": 1000.0 } },
          "safety": { "requireExternalHardwiredEStop": true, "allowMotionWithoutVerifiedProfile": false }
        }
        """;

        var result = SettingsLoader.LoadFromJson(json);

        Assert.True(result.IsSuccess);
        Assert.Equal("GRBL.json", result.Settings!.Controller.SelectedProfile);
        Assert.False(result.Settings.Controller.HardwareMotionEnabled);
    }

    [Fact]
    public void SettingsLoader_ReportsMalformedJson()
    {
        var result = SettingsLoader.LoadFromJson("{ invalid json");

        Assert.False(result.IsSuccess);
        Assert.Null(result.Settings);
        Assert.Contains(result.Errors, error => error.Contains("JSON is invalid"));
    }

    [Fact]
    public void SettingsLoader_RejectsUnsafeSettingsInsteadOfReturningThem()
    {
        const string json = """
        {
          "schemaVersion": 1,
          "ui": { "language": "en" },
          "machine": { "units": "mm", "activeAxes": ["X"], "preparedAxes": ["X"] },
          "controller": { "hardwareMotionEnabled": true },
          "simulation": { "enabled": true, "jogStepMm": 1, "softLimitsMm": { "minimum": -10, "maximum": 10 } },
          "safety": { "requireExternalHardwiredEStop": true, "allowMotionWithoutVerifiedProfile": false }
        }
        """;

        var result = SettingsLoader.LoadFromJson(json);

        Assert.False(result.IsSuccess);
        Assert.Null(result.Settings);
        Assert.Contains(result.Errors, error => error.Contains("Hardware motion"));
    }

    [Fact]
    public void SettingsLoader_ReportsMissingFileWithoutCreatingIt()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");

        var result = SettingsLoader.LoadFromFile(path);

        Assert.False(result.IsSuccess);
        Assert.False(File.Exists(path));
        Assert.Contains(result.Errors, error => error.Contains("not found"));
    }

}
