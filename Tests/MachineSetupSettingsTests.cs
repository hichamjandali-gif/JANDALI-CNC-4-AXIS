using JandaliCnc4Axis.Core.Cam;

using JandaliCnc4Axis.Core.Settings;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class MachineSetupSettingsTests
{
    [Fact]
    public void MachineSetupSettingsRoundTripPersistsWorkOffsetsAndToolRegisters()
    {
        var path = Path.Combine(Path.GetTempPath(), "JandaliCnc4Axis-" + Guid.NewGuid().ToString("N"), "Settings.json");
        try
        {
            var settings = new ApplicationSettings
            {
                SchemaVersion = 1,
                Machine = new MachineSettings { Units = "mm", ActiveAxes = new() { "X", "Y", "Z", "A" }, PreparedAxes = new() { "X", "Y", "Z", "A", "B" } },
                Controller = new ControllerSettings { HardwareMotionEnabled = false },
                Simulation = new SimulationSettings(),
                Safety = new SafetySettings(),
                MachineSetup = new MachineSetupSettings
                {
                    AxisMode = MachineAxisMode.FourAxis,
                    WorkOffsets = Enumerable.Range(54, 6).ToDictionary(x => x.ToString(), x => new WorkOffsetSettings { Enabled = true, X = x, Y = x + 1, Z = x + 2 }),
                    ToolTable = new Dictionary<string, ToolRegisterSettings> { ["3"] = new() { H = 42.5, D = 8 } }
                }
            };
            var saved = SettingsStore.SaveToFile(path, settings);
            Assert.True(saved.IsSuccess, string.Join("|", saved.Errors));
            var loaded = SettingsLoader.LoadFromFile(path);
            Assert.True(loaded.IsSuccess, string.Join("|", loaded.Errors));
            Assert.True(loaded.Settings!.MachineSetup.WorkOffsets["54"].Enabled);
            Assert.Equal(54, loaded.Settings.MachineSetup.WorkOffsets["54"].X);
            Assert.Equal(42.5, loaded.Settings.MachineSetup.ToolTable["3"].H);
            Assert.Equal(8, loaded.Settings.MachineSetup.ToolTable["3"].D);
        }
        finally
        {
            var directory = Path.GetDirectoryName(path);
            if (directory is not null && Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void MotionPlannerSettingsRoundTripPersistsCurveRotaryRadiusAndAxisLimits()
    {
        var path = Path.Combine(Path.GetTempPath(), "JandaliCnc4Axis-" + Guid.NewGuid().ToString("N"), "Settings.json");
        try
        {
            var settings = new ApplicationSettings
            {
                SchemaVersion = 1,
                Machine = new MachineSettings { Units = "mm", ActiveAxes = new() { "X", "Y", "Z", "A" }, PreparedAxes = new() { "X", "Y", "Z", "A" } },
                Controller = new ControllerSettings { HardwareMotionEnabled = false },
                Simulation = new SimulationSettings(),
                Safety = new SafetySettings(),
                MachineSetup = new MachineSetupSettings { AxisMode = MachineAxisMode.FourAxis },
                MotionPlanner = new MotionPlannerSettings
                {
                    CurveType = "SCurve", FourAxisEnabled = true, AAxisEnabled = true,
                    RotaryRadiusMm = 32.5, JunctionDeviationMm = 0.03, SamplePeriodSeconds = 0.005,
                    X = new AxisMotionLimitSettings { MaximumVelocity = 120, MaximumAcceleration = 300, MaximumJerk = 1500 },
                    Y = new AxisMotionLimitSettings { MaximumVelocity = 110, MaximumAcceleration = 280, MaximumJerk = 1400 },
                    Z = new AxisMotionLimitSettings { MaximumVelocity = 80, MaximumAcceleration = 200, MaximumJerk = 1000 },
                    A = new AxisMotionLimitSettings { MaximumVelocity = 90, MaximumAcceleration = 180, MaximumJerk = 720 }
                }
            };
            var saved = SettingsStore.SaveToFile(path, settings);
            Assert.True(saved.IsSuccess, string.Join("|", saved.Errors));
            var loaded = SettingsLoader.LoadFromFile(path);
            Assert.True(loaded.IsSuccess, string.Join("|", loaded.Errors));
            Assert.Equal("SCurve", loaded.Settings!.MotionPlanner.CurveType);
            Assert.True(loaded.Settings.MotionPlanner.FourAxisEnabled);
            Assert.True(loaded.Settings.MotionPlanner.AAxisEnabled);
            Assert.True(loaded.Settings.MotionPlanner.RotaryRadiusMm.HasValue);
            Assert.Equal(32.5, loaded.Settings.MotionPlanner.RotaryRadiusMm.Value);
            Assert.Equal(90, loaded.Settings.MotionPlanner.A.MaximumVelocity);
            Assert.Equal(720, loaded.Settings.MotionPlanner.A.MaximumJerk);
        }
        finally
        {
            var directory = Path.GetDirectoryName(path);
            if (directory is not null && Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void SettingsValidatorRejectsPartialMotionPlannerLimits()
    {
        var settings = new ApplicationSettings
        {
            SchemaVersion = 1,
            Machine = new MachineSettings { Units = "mm", ActiveAxes = new() { "X", "Y", "Z" }, PreparedAxes = new() { "X", "Y", "Z", "A" } },
            Controller = new ControllerSettings(),
            Simulation = new SimulationSettings(),
            Safety = new SafetySettings()
        };
        settings.MotionPlanner.X.MaximumVelocity = 100;
        var result = SettingsValidator.Validate(settings);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("Motion planner X maximum velocity"));
    }

    [Fact]
    public void AxisModeReturnsOnlyXyzOrXyza()
    {
        Assert.Equal(new[] { "X", "Y", "Z" }, MachineAxisMode.GetActiveAxes(MachineAxisMode.ThreeAxis));
        Assert.Equal(new[] { "X", "Y", "Z", "A" }, MachineAxisMode.GetActiveAxes(MachineAxisMode.FourAxis));
        Assert.Throws<ArgumentOutOfRangeException>(() => MachineAxisMode.GetActiveAxes("FiveAxis"));
    }

    [Fact]
    public void SavedMachineSetupIsPassedToUnifiedInterpreterForOffsetsAndHAndDRegisters()
    {
        var setup = new MachineSetupSettings();
        setup.WorkOffsets["54"] = new WorkOffsetSettings { Enabled = true, X = 100, Y = 20, Z = 5 };
        setup.ToolTable["2"] = new ToolRegisterSettings { H = 12.5, D = 8 };
        var options = MachineSetupInterpreterOptionsFactory.Create(setup);
        var result = UnifiedGCodeInterpreter.Interpret(
            "G54 G43 H2 G0 X1 Y2 Z3\nG41 D2 G1 X11 Y2 F100\nM30", options: options);
        Assert.True(result.IsValid, string.Join("|", result.Program.Errors.Select(x => x.Message)));
        Assert.Equal(101, result.Program.Moves[0].End.X, 3);
        Assert.Equal(20.5, result.Program.Moves[0].End.Z, 3);
        Assert.Equal(26, result.Program.Moves[^1].End.Y, 3);
    }

    [Fact]
    public void DisabledWorkOffsetIsNotSilentlyAppliedAsZero()
    {
        var setup = new MachineSetupSettings();
        setup.WorkOffsets["55"].Enabled = false;
        var options = MachineSetupInterpreterOptionsFactory.Create(setup);
        var result = UnifiedGCodeInterpreter.Interpret("G55 G0 X1\nM30", options: options);
        Assert.False(result.IsValid);
        Assert.Contains(result.Program.Errors, error => error.Code == "WORK_OFFSET_MISSING");
    }

    [Fact]
    public void SettingsValidatorRejectsInvalidToolRegisterAndOffsetValues()
    {
        var settings = new ApplicationSettings
        {
            SchemaVersion = 1,
            Machine = new MachineSettings { Units = "mm", ActiveAxes = new() { "X", "Y", "Z" }, PreparedAxes = new() { "X", "Y", "Z", "A" } },
            Controller = new ControllerSettings(),
            Simulation = new SimulationSettings(),
            Safety = new SafetySettings()
        };
        settings.MachineSetup.ToolTable["1"] = new ToolRegisterSettings { H = double.NaN, D = -1 };
        settings.MachineSetup.WorkOffsets["54"].X = double.PositiveInfinity;
        var result = SettingsValidator.Validate(settings);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("Tool table entry"));
        Assert.Contains(result.Errors, error => error.Contains("Work offset G54"));
    }
}
