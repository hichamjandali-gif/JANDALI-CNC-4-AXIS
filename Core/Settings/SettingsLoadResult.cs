namespace JandaliCnc4Axis.Core.Settings;

public sealed record SettingsLoadResult(
    ApplicationSettings? Settings,
    IReadOnlyList<string> Errors)
{
    public bool IsSuccess => Settings is not null && Errors.Count == 0;

    public static SettingsLoadResult Success(ApplicationSettings settings) =>
        new(settings, Array.Empty<string>());

    public static SettingsLoadResult Failure(params string[] errors) =>
        new(null, errors);
}
