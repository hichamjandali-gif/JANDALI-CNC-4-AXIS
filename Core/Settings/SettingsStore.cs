using System.IO;
using System.Text;
using System.Text.Json;

namespace JandaliCnc4Axis.Core.Settings;

/// <summary>
/// Writes validated settings on explicit request. The temporary file is created
/// beside the destination so replacement stays on the same volume. Existing
/// settings are preserved as a uniquely named backup before replacement.
/// </summary>
public static class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public static SettingsSaveResult SaveToFile(string? path, ApplicationSettings? settings)
    {
        if (string.IsNullOrWhiteSpace(path))
            return SettingsSaveResult.Failure("Settings destination path is required.");

        var validation = SettingsValidator.Validate(settings);
        if (!validation.IsValid)
            return new SettingsSaveResult(false, null, validation.Errors);

        string? temporaryPath = null;
        try
        {
            var fullPath = Path.GetFullPath(path);
            var directory = Path.GetDirectoryName(fullPath);
            if (string.IsNullOrWhiteSpace(directory))
                return SettingsSaveResult.Failure("Settings destination directory is invalid.");

            Directory.CreateDirectory(directory);
            temporaryPath = Path.Combine(directory,
                $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");

            var json = JsonSerializer.Serialize(settings, JsonOptions);
            var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(json);

            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew,
                FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(flushToDisk: true);
            }

            string? backupPath = null;
            if (File.Exists(fullPath))
            {
                backupPath = $"{fullPath}.bak-{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}";
                File.Replace(temporaryPath, fullPath, backupPath, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(temporaryPath, fullPath);
            }

            temporaryPath = null;
            return SettingsSaveResult.Success(backupPath);
        }
        catch (UnauthorizedAccessException)
        {
            return SettingsSaveResult.Failure("Access denied while saving settings.");
        }
        catch (IOException ex)
        {
            return SettingsSaveResult.Failure($"Could not save settings atomically: {ex.Message}");
        }
        catch (ArgumentException ex)
        {
            return SettingsSaveResult.Failure($"Invalid settings destination: {ex.Message}");
        }
        catch (NotSupportedException ex)
        {
            return SettingsSaveResult.Failure($"Settings destination is not supported: {ex.Message}");
        }
        finally
        {
            if (temporaryPath is not null && File.Exists(temporaryPath))
            {
                try { File.Delete(temporaryPath); }
                catch (IOException) { /* Preserve the original save error. */ }
                catch (UnauthorizedAccessException) { /* Preserve the original save error. */ }
            }
        }
    }

    /// <summary>Validates a backup before restoring it through the same atomic save path.</summary>
    public static SettingsSaveResult RestoreBackup(string? backupPath, string? destinationPath)
    {
        var backup = SettingsLoader.LoadFromFile(backupPath);
        if (!backup.IsSuccess)
            return SettingsSaveResult.Failure(
                new[] { "Backup is invalid and was not restored." }.Concat(backup.Errors).ToArray());

        return SaveToFile(destinationPath, backup.Settings);
    }
}
