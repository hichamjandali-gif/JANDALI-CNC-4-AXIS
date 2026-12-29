namespace JandaliCnc4Axis.Core.Profiles;

public sealed record BoardProfileValidationResult(
    BoardProfile? Profile,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings)
{
    public bool IsValid => Profile is not null && Errors.Count == 0;
    public bool HardwareMotionAllowed => false;
}
