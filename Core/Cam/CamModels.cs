namespace JandaliCnc4Axis.Core.Cam;

/// <summary>Explicit work-coordinate datum and safe heights. Null means not configured.</summary>
public sealed class CamSetup
{
    public double? WorkOriginX { get; set; }
    public double? WorkOriginY { get; set; }
    public double? WorkOriginZ { get; set; }
    public double? ClearanceHeight { get; set; }
    public double? SafeHeight { get; set; }
}

public enum CamOperationType { Profile, Pocket, Drilling, Facing }

public sealed record CamValidationResult(IReadOnlyList<string> Errors)
{
    public bool IsValid => Errors.Count == 0;
}
