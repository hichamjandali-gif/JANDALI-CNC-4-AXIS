using JandaliCnc4Axis.Core.Machine;
using JandaliCnc4Axis.Core.Settings;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class MachineConfigurationSettingsTests
{
    private static ApplicationSettings ValidSettings() => new()
    {
        SchemaVersion = 1,
        Application = new ApplicationMetadata { Name = "JANDALI CNC", Version = "test", Target = "Windows" },
        Ui = new UiSettings { Language = "en", Theme = "dark" },
        Machine = new MachineSettings { Units = "mm", ActiveAxes = new() { "X", "Y", "Z", "A" }, PreparedAxes = new() { "X", "Y", "Z", "A", "B" } },
        Controller = new ControllerSettings { SelectedProfile = "GRBL.json", HardwareMotionEnabled = false },
        Simulation = new SimulationSettings { Enabled = true, JogStepMm = 1, JogStepDegrees = 1, SoftLimitsMm = new SoftLimitSettings { Minimum = -100, Maximum = 100 }, SoftLimitsDegrees = new SoftLimitSettings { Minimum = -360, Maximum = 360 } },
        Safety = new SafetySettings { RequireExternalHardwiredEStop = true, AllowMotionWithoutVerifiedProfile = false },
        MachineSetup = new MachineSetupSettings { AxisMode = "FourAxis" },
        MotionPlanner = new MotionPlannerSettings(),
        MachineConfiguration = new MachineConfiguration
        {
            AxisMode = JandaliCnc4Axis.Core.Machine.MachineAxisMode.FourAxis,
            Axes = new[]
            {
                new AxisMachineConfiguration { Axis = MachineAxis.X },
                new AxisMachineConfiguration { Axis = MachineAxis.Y },
                new AxisMachineConfiguration { Axis = MachineAxis.Z },
                new AxisMachineConfiguration { Axis = MachineAxis.A, Enabled = true }
            }
        }
    };

    [Fact]
    public void SettingsStorePersistsMachineConfigurationAndCreatesValidatedBackup()
    {
        var directory = Path.Combine(Path.GetTempPath(), "JandaliCncPhase22", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "Settings.json");
        try
        {
            var settings = ValidSettings();
            settings.Simulation.MpgAxis = "A";
            settings.Simulation.MpgRotaryIncrementDegrees = 0.01;
            settings.Simulation.MpgDetents = 25;
            settings.Simulation.ContinuousJogEnabled = true;
            var first = SettingsStore.SaveToFile(path, settings);
            Assert.True(first.IsSuccess, string.Join("; ", first.Errors));
            Assert.Null(first.BackupPath);

            settings.MachineConfiguration = settings.MachineConfiguration with
            {
                DisplayName = "JANDALI SIMULATION TEST"
            };
            var second = SettingsStore.SaveToFile(path, settings);
            Assert.True(second.IsSuccess, string.Join("; ", second.Errors));
            Assert.NotNull(second.BackupPath);
            Assert.True(File.Exists(second.BackupPath));

            var loaded = SettingsLoader.LoadFromFile(path);
            Assert.True(loaded.IsSuccess, string.Join("; ", loaded.Errors));
            Assert.Equal("JANDALI SIMULATION TEST", loaded.Settings!.MachineConfiguration.DisplayName);
            Assert.Equal("A", loaded.Settings.Simulation.MpgAxis);
            Assert.Equal(0.01, loaded.Settings.Simulation.MpgRotaryIncrementDegrees);
            Assert.Equal(25, loaded.Settings.Simulation.MpgDetents);
            Assert.True(loaded.Settings.Simulation.ContinuousJogEnabled);
            var backup = SettingsLoader.LoadFromFile(second.BackupPath);
            Assert.True(backup.IsSuccess, string.Join("; ", backup.Errors));
            Assert.NotEqual("JANDALI SIMULATION TEST", backup.Settings!.MachineConfiguration.DisplayName);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void SettingsValidatorRejectsUnsafeMpgPreferenceValues()
    {
        var settings = ValidSettings();
        settings.Simulation.MpgDetents = 1001;
        settings.Simulation.MpgAxis = "B";
        var validation = SettingsValidator.Validate(settings);
        Assert.False(validation.IsValid);
        Assert.Contains(validation.Errors, error => error.Contains("mpgAxis"));
        Assert.Contains(validation.Errors, error => error.Contains("detent count"));
    }

    [Fact]
    public void SettingsValidatorRejectsUnknownMachineConfigurationEnumValues()
    {
        var settings = ValidSettings();
        settings.MachineConfiguration = settings.MachineConfiguration with
        {
            AxisMode = (JandaliCnc4Axis.Core.Machine.MachineAxisMode)99
        };
        var validation = SettingsValidator.Validate(settings);
        Assert.False(validation.IsValid);
        Assert.Contains(validation.Errors, error => error.Contains("Machine axis mode value is invalid"));
    }
}
