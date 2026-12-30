using JandaliCnc4Axis.Core.Models;
using JandaliCnc4Axis.Core.Profiles;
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
    public void SettingsValidator_RejectsFutureBAxisAsActiveInFourAxisFoundation()
    {
        var settings = CreateValidSettings();
        settings.Machine.ActiveAxes.Add("B");

        var result = SettingsValidator.Validate(settings);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("B is a prepared future axis"));
    }

    [Fact]
    public void SettingsValidator_RejectsDisabledSimulationAndInvalidRotaryStep()
    {
        var settings = CreateValidSettings();
        settings.Simulation.Enabled = false;
        settings.Simulation.JogStepDegrees = double.NaN;

        var result = SettingsValidator.Validate(settings);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("Simulation must remain enabled"));
        Assert.Contains(result.Errors, error => error.Contains("jogStepDegrees"));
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
    public void SettingsLoader_LoadsTheBundledSettingsFileAndRotaryDefaults()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Application", "Settings", "Settings.json");

        var result = SettingsLoader.LoadFromFile(path);

        Assert.True(result.IsSuccess, string.Join("; ", result.Errors));
        Assert.Equal(1.0, result.Settings!.Simulation.JogStepDegrees);
        Assert.Equal(-360.0, result.Settings.Simulation.SoftLimitsDegrees.Minimum);
        Assert.Equal(360.0, result.Settings.Simulation.SoftLimitsDegrees.Maximum);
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

    [Fact]
    public void BoardProfileValidator_AcceptsValidProfileButKeepsHardwareMotionDisabled()
    {
        const string json = """
        {
          "schemaVersion": 1,
          "id": "test-board",
          "displayName": { "en": "Test Board", "ar": "لوحة اختبار" },
          "connection": { "type": "Serial", "status": "profile_only_not_connected" },
          "controller": { "supportedAxes": ["X", "Y", "Z"] },
          "pins": {
            "axes": {
              "X": { "step": "D2", "dir": "D5" },
              "Y": { "step": "D3", "dir": "D6" },
              "Z": { "step": "D4", "dir": "D7" }
            }
          },
          "safety": { "motionEnabled": false }
        }
        """;

        var result = BoardProfileValidator.Validate(json);

        Assert.True(result.IsValid);
        Assert.Equal(BoardProfileReadiness.Unverified, result.Profile!.Readiness);
        Assert.False(result.HardwareMotionAllowed);
        Assert.False(result.Profile.HardwareMotionAllowed);
    }

    [Fact]
    public void BoardProfileValidator_AcceptsIncompletePinMapAsProfileOnly()
    {
        const string json = """
        {
          "schemaVersion": 1,
          "id": "template-board",
          "displayName": { "en": "Template", "ar": "قالب" },
          "connection": { "type": "USB", "status": "profile_only_no_plugin" },
          "controller": { "supportedAxes": ["X", "Y", "Z", "A"] },
          "pins": {
            "axes": {
              "X": { "step": null, "dir": null },
              "Y": { "step": null, "dir": null },
              "Z": { "step": null, "dir": null },
              "A": { "step": null, "dir": null }
            }
          },
          "safety": { "motionEnabled": false }
        }
        """;

        var result = BoardProfileValidator.Validate(json);

        Assert.True(result.IsValid);
        Assert.Equal(BoardProfileReadiness.Incomplete, result.Profile!.Readiness);
        Assert.False(result.HardwareMotionAllowed);
    }

    [Fact]
    public void BoardProfileValidator_RejectsHardwareMotionEnabled()
    {
        const string json = """
        {
          "schemaVersion": 1,
          "id": "unsafe",
          "displayName": { "en": "Unsafe", "ar": "غير آمن" },
          "connection": { "type": "Serial", "status": "verified" },
          "controller": { "supportedAxes": ["X"] },
          "pins": { "axes": { "X": { "step": 2, "dir": 5 } } },
          "safety": { "motionEnabled": true }
        }
        """;

        var result = BoardProfileValidator.Validate(json);

        Assert.False(result.IsValid);
        Assert.False(result.HardwareMotionAllowed);
        Assert.Contains(result.Errors, error => error.Contains("motionEnabled"));
    }

    [Fact]
    public void BoardProfileValidator_RejectsUnknownAndDuplicateAxes()
    {
        const string json = """
        {
          "schemaVersion": 1,
          "id": "bad-axes",
          "displayName": { "en": "Bad axes", "ar": "محاور خاطئة" },
          "connection": { "type": "Serial", "status": "profile_only" },
          "controller": { "supportedAxes": ["X", "Q", "X"] },
          "pins": { "axes": { "X": { "step": 2, "dir": 5 } } },
          "safety": { "motionEnabled": false }
        }
        """;

        var result = BoardProfileValidator.Validate(json);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("Unknown supported axis"));
        Assert.Contains(result.Errors, error => error.Contains("Duplicate supported axis"));
    }


    [Fact]
    public void BoardProfileValidator_RejectsInvalidPinValueTypes()
    {
        const string json = """
        {
          "schemaVersion": 1,
          "id": "invalid-pin",
          "displayName": { "en": "Invalid pin", "ar": "دبوس غير صالح" },
          "connection": { "type": "LPT", "status": "profile_only" },
          "controller": { "supportedAxes": ["X"] },
          "pins": { "axes": { "X": { "step": true, "dir": -2 } } },
          "safety": { "motionEnabled": false }
        }
        """;

        var result = BoardProfileValidator.Validate(json);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("step/dir pins must be strings"));
    }

    [Fact]
    public void BoardProfileValidator_RejectsMalformedJson()
    {
        var result = BoardProfileValidator.Validate("{ broken");

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("JSON is invalid"));
    }

    [Fact]
    public void BoardProfileLoader_ValidatesEveryBundledBoardProfileWithoutAuthorizingMotion()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "BoardProfiles");
        var files = Directory.GetFiles(directory, "*.json");

        Assert.Equal(8, files.Length);

        foreach (var file in files)
        {
            var result = BoardProfileLoader.LoadFromFile(file);
            Assert.True(result.IsValid, $"{Path.GetFileName(file)}: {string.Join("; ", result.Errors)}");
            Assert.False(result.HardwareMotionAllowed);
            Assert.False(result.Profile!.HardwareMotionAllowed);
            Assert.Contains(result.Profile.Readiness,
                new[] { BoardProfileReadiness.Incomplete, BoardProfileReadiness.Unverified });
        }

        var grbl = BoardProfileLoader.LoadFromFile(Path.Combine(directory, "GRBL.json"));
        Assert.Equal(new[] { "X", "Y", "Z" }, grbl.Profile!.SupportedAxes);
    }

    [Fact]
    public void SettingsStore_SaveCreatesFileAndReloadsValidatedSettings()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "Settings.json");
        try
        {
            var settings = CreateValidSettings();
            var saved = SettingsStore.SaveToFile(path, settings);

            Assert.True(saved.IsSuccess, string.Join("; ", saved.Errors));
            Assert.Null(saved.BackupPath);
            var loaded = SettingsLoader.LoadFromFile(path);
            Assert.True(loaded.IsSuccess);
            Assert.Equal("GRBL.json", loaded.Settings!.Controller.SelectedProfile);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void SettingsStore_CreatesBackupAndCanRestoreItAfterCorruption()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "Settings.json");
        try
        {
            var original = CreateValidSettings();
            Assert.True(SettingsStore.SaveToFile(path, original).IsSuccess);

            var changed = CreateValidSettings();
            changed.Ui.Language = "ar";
            var saved = SettingsStore.SaveToFile(path, changed);

            Assert.True(saved.IsSuccess, string.Join("; ", saved.Errors));
            Assert.NotNull(saved.BackupPath);
            Assert.True(File.Exists(saved.BackupPath));

            var backup = SettingsLoader.LoadFromFile(saved.BackupPath);
            Assert.True(backup.IsSuccess);
            Assert.Equal("en", backup.Settings!.Ui.Language);

            File.WriteAllText(path, "{ corrupted");
            var restored = SettingsStore.RestoreBackup(saved.BackupPath, path);

            Assert.True(restored.IsSuccess, string.Join("; ", restored.Errors));
            var final = SettingsLoader.LoadFromFile(path);
            Assert.True(final.IsSuccess);
            Assert.Equal("en", final.Settings!.Ui.Language);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void SettingsStore_RejectsUnsafeSettingsWithoutOverwritingExistingFile()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "Settings.json");
        try
        {
            Assert.True(SettingsStore.SaveToFile(path, CreateValidSettings()).IsSuccess);
            var before = File.ReadAllText(path);

            var unsafeSettings = CreateValidSettings();
            unsafeSettings.Controller.HardwareMotionEnabled = true;
            var result = SettingsStore.SaveToFile(path, unsafeSettings);

            Assert.False(result.IsSuccess);
            Assert.Equal(before, File.ReadAllText(path));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }


    [Fact]
    public void SettingsValidator_RequiresRotarySoftLimitsToIncludeZero()
    {
        var settings = CreateValidSettings();
        settings.Simulation.SoftLimitsDegrees.Minimum = 1;

        var result = SettingsValidator.Validate(settings);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("Rotary soft limits must include zero"));
    }

    private static ApplicationSettings CreateValidSettings() => new()
    {
        SchemaVersion = 1,
        Application = new ApplicationMetadata
        {
            Name = "JANDALI CNC 4 AXIS",
            Version = "0.1.0",
            Target = "Windows 10/11"
        },
        Ui = new UiSettings { Language = "en", Theme = "dark" },
        Machine = new MachineSettings
        {
            Units = "mm",
            ActiveAxes = new() { "X", "Y", "Z", "A" },
            PreparedAxes = new() { "X", "Y", "Z", "A", "B" }
        },
        Controller = new ControllerSettings
        {
            SelectedProfile = "GRBL.json",
            HardwareMotionEnabled = false
        },
        Simulation = new SimulationSettings
        {
            Enabled = true,
            JogStepMm = 1.0,
            SoftLimitsMm = new SoftLimitSettings { Minimum = -1000, Maximum = 1000 }
        },
        Safety = new SafetySettings
        {
            RequireExternalHardwiredEStop = true,
            AllowMotionWithoutVerifiedProfile = false
        }
    };

}
