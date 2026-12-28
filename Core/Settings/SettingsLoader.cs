using System.IO;
using System.Text.Json;

namespace JandaliCnc4Axis.Core.Settings;

/// <summary>
/// Reads settings without modifying the source file. Invalid or missing settings
/// are reported to the caller; defaults are never silently substituted.
/// </summary>
public static class SettingsLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static SettingsLoadResult LoadFromFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return SettingsLoadResult.Failure("Settings file path is required.");

        try
        {
            if (!File.Exists(path))
                return SettingsLoadResult.Failure($"Settings file was not found: {path}");

            var json = File.ReadAllText(path);
            return LoadFromJson(json);
        }
        catch (UnauthorizedAccessException)
        {
            return SettingsLoadResult.Failure($"Access denied while reading settings file: {path}");
        }
        catch (IOException ex)
        {
            return SettingsLoadResult.Failure($"Could not read settings file: {ex.Message}");
        }
    }

    public static SettingsLoadResult LoadFromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return SettingsLoadResult.Failure("Settings JSON is empty.");

        ApplicationSettings? settings;
        try
        {
            settings = JsonSerializer.Deserialize<ApplicationSettings>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            var location = ex.LineNumber is null
                ? string.Empty
                : $" (line {ex.LineNumber + 1}, byte {ex.BytePositionInLine + 1})";
            return SettingsLoadResult.Failure($"Settings JSON is invalid{location}: {ex.Message}");
        }

        var validation = SettingsValidator.Validate(settings);
        if (!validation.IsValid)
            return new SettingsLoadResult(null, validation.Errors);

        return SettingsLoadResult.Success(settings!);
    }
}
