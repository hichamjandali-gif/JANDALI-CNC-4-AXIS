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
