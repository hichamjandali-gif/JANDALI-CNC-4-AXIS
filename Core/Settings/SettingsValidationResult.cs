namespace JandaliCnc4Axis.Core.Settings;

public sealed record SettingsValidationResult(IReadOnlyList<string> Errors)
{
    public bool IsValid => Errors.Count == 0;
}
