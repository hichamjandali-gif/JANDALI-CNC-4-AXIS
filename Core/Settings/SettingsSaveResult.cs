namespace JandaliCnc4Axis.Core.Settings;

public sealed record SettingsSaveResult(
    bool IsSuccess,
    string? BackupPath,
    IReadOnlyList<string> Errors)
{
    public static SettingsSaveResult Success(string? backupPath = null) =>
        new(true, backupPath, Array.Empty<string>());

    public static SettingsSaveResult Failure(params string[] errors) =>
        new(false, null, errors);
}
