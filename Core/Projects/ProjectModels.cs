using JandaliCnc4Axis.Core.Cam;
using JandaliCnc4Axis.Core.Drawing;

namespace JandaliCnc4Axis.Core.Projects;

/// <summary>Portable, versioned project document. Units apply to geometry, stock and tool dimensions.</summary>
public sealed class ProjectDocument
{
    public int SchemaVersion { get; set; } = 1;
    public string ApplicationVersion { get; set; } = "0.1.0";
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ModifiedUtc { get; set; } = DateTimeOffset.UtcNow;
    public string Units { get; set; } = "mm";
    public ProjectGridSettings Grid { get; set; } = new();
    public ProjectStock? Stock { get; set; }
    public CamSetup? Cam { get; set; }
    public List<ProjectTool> Tools { get; set; } = new();
    public List<ProjectOperation> Operations { get; set; } = new();
    public List<DrawingShape> Shapes { get; set; } = new();
}

public sealed class ProjectGridSettings
{
    public bool Visible { get; set; } = true;
    public bool Snap { get; set; } = true;
    public double Spacing { get; set; } = 5;
}

/// <summary>Unset dimensions remain null; safety-critical stock values are never inferred.</summary>
public sealed class ProjectStock
{
    public string Material { get; set; } = string.Empty;
    public double? Length { get; set; }
    public double? Width { get; set; }
    public double? Height { get; set; }
}

public sealed class ProjectTool
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = "EndMill";
    public double Diameter { get; set; }
    public int Flutes { get; set; }
    public double? CuttingLength { get; set; }
    public double CornerRadius { get; set; }
    public double TipAngleDegrees { get; set; }
    public double FeedRate { get; set; }
    public double PlungeRate { get; set; }
    public int SpindleSpeedRpm { get; set; }
    public double MaxStepDown { get; set; }
    public double MaxStepOver { get; set; }
}

public sealed class ProjectOperation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public Guid? ToolId { get; set; }
    public bool Enabled { get; set; } = true;
    public int Order { get; set; } = 1;
    public double? Depth { get; set; }
    public double? StepDown { get; set; }
    public double? StepOver { get; set; }
    public double? PeckDepth { get; set; }
    public double? StockToLeave { get; set; }
    public Dictionary<string, double> Parameters { get; set; } = new(StringComparer.Ordinal);
}
