using System.IO;

namespace JandaliCnc4Axis.Core.Profiles;

/// <summary>Reads profile files without changing them and validates before returning.</summary>
public static class BoardProfileLoader
{
    public static BoardProfileValidationResult LoadFromFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return Failure("Board profile file path is required.");

        try
        {
            if (!File.Exists(path))
                return Failure($"Board profile file was not found: {path}");

            return BoardProfileValidator.Validate(File.ReadAllText(path));
        }
        catch (UnauthorizedAccessException)
        {
            return Failure($"Access denied while reading board profile: {path}");
        }
        catch (IOException ex)
        {
            return Failure($"Could not read board profile: {ex.Message}");
        }
    }

    private static BoardProfileValidationResult Failure(string error) =>
        new(null, new[] { error }, Array.Empty<string>());
}
