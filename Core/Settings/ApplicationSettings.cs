using JandaliCnc4Axis.Core.Machine;

namespace JandaliCnc4Axis.Core.Settings;

public sealed class ApplicationSettings
{
    public int SchemaVersion { get; set; }
    public ApplicationMetadata Application { get; set; } = new();
    public UiSettings Ui { get; set; } = new();
    public MachineSettings Machine { get; set; } = new();
    public ControllerSettings Controller { get; set; } = new();
    public SimulationSettings Simulation { get; set; } = new();
    public SafetySettings Safety { get; set; } = new();
    public MachineSetupSettings MachineSetup { get; set; } = new();
    public MotionPlannerSettings MotionPlanner { get; set; } = new();
    public MachineConfiguration MachineConfiguration { get; set; } = new()
    {
        AxisMode = global::JandaliCnc4Axis.Core.Machine.MachineAxisMode.FourAxis,
        Axes = new[]
        {
            new AxisMachineConfiguration { Axis = MachineAxis.X },
            new AxisMachineConfiguration { Axis = MachineAxis.Y },
            new AxisMachineConfiguration { Axis = MachineAxis.Z },
            new AxisMachineConfiguration { Axis = MachineAxis.A, Enabled = true }
        }
    };
}

public sealed class ApplicationMetadata
{
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
}

public sealed class UiSettings
{
    public string Language { get; set; } = "en";
    public string Theme { get; set; } = "dark";
}

public sealed class MachineSettings
{
    public string Units { get; set; } = "mm";
    public List<string> ActiveAxes { get; set; } = new();
    public List<string> PreparedAxes { get; set; } = new();
}

public sealed class ControllerSettings
{
    public string SelectedProfile { get; set; } = string.Empty;
    public bool HardwareMotionEnabled { get; set; }
}

public sealed class SimulationSettings
{
    public bool Enabled { get; set; } = true;
    public double JogStepMm { get; set; } = 1.0;
    public double JogStepDegrees { get; set; } = 1.0;
    public string MpgAxis { get; set; } = "X";
    public double MpgLinearIncrementMm { get; set; } = 0.1;
    public double MpgRotaryIncrementDegrees { get; set; } = 0.1;
    public int MpgDetents { get; set; } = 10;
    public bool ContinuousJogEnabled { get; set; }
    public SoftLimitSettings SoftLimitsMm { get; set; } = new();
    public SoftLimitSettings SoftLimitsDegrees { get; set; } = new()
    {
        Minimum = -360,
        Maximum = 360
    };
}

public sealed class SoftLimitSettings
{
    public double Minimum { get; set; } = -1000;
    public double Maximum { get; set; } = 1000;
}

public sealed class SafetySettings
{
    public bool RequireExternalHardwiredEStop { get; set; } = true;
    public bool AllowMotionWithoutVerifiedProfile { get; set; }
}

public sealed class MachineSetupSettings
{
    public string AxisMode { get; set; } = "FourAxis";
    public Dictionary<string, WorkOffsetSettings> WorkOffsets { get; set; } = new()
    {
        ["54"] = new() { Enabled = true }, ["55"] = new(), ["56"] = new(),
        ["57"] = new(), ["58"] = new(), ["59"] = new()
    };
    public Dictionary<string, ToolRegisterSettings> ToolTable { get; set; } = new();
}

public sealed class WorkOffsetSettings
{
    public bool Enabled { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
}

public sealed class ToolRegisterSettings
{
    public double H { get; set; }
    public double D { get; set; }
}

public sealed class MotionPlannerSettings
{
    public string CurveType { get; set; } = "Trapezoidal";
    public bool FourAxisEnabled { get; set; }
    public bool AAxisEnabled { get; set; }
    public double? RotaryRadiusMm { get; set; }
    public double JunctionDeviationMm { get; set; } = 0.02;
    public double SamplePeriodSeconds { get; set; } = 0.01;
    public AxisMotionLimitSettings X { get; set; } = new();
    public AxisMotionLimitSettings Y { get; set; } = new();
    public AxisMotionLimitSettings Z { get; set; } = new();
    public AxisMotionLimitSettings A { get; set; } = new();
}

public sealed class AxisMotionLimitSettings
{
    public double MaximumVelocity { get; set; }
    public double MaximumAcceleration { get; set; }
    public double MaximumJerk { get; set; }
    public double? Minimum { get; set; }
    public double? Maximum { get; set; }
}
