using JandaliCnc4Axis.Core.Cam;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using JandaliCnc4Axis.Core.Drawing;

namespace JandaliCnc4Axis.Core.Projects;

public sealed record ProjectSaveResult(bool IsSuccess, string? BackupPath, IReadOnlyList<string> Errors);
public sealed record ProjectLoadResult(ProjectDocument? Project, IReadOnlyList<string> Errors, bool IsUnsupportedVersion = false)
{
    public bool IsSuccess => Project is not null && Errors.Count == 0;
}

/// <summary>Reads and writes .jcnc project files without silently replacing invalid data.</summary>
public static class ProjectStore
{
    public const int CurrentSchemaVersion = 1;
    public const string FileExtension = ".jcnc";

    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            WriteIndented = true
        };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    public static ProjectSaveResult SaveToFile(string? path, ProjectDocument? project, bool createBackup = true)
    {
        if (string.IsNullOrWhiteSpace(path))
            return SaveFailure("Project file path is required.");
        var validation = Validate(project);
        if (validation.Count > 0)
            return new ProjectSaveResult(false, null, validation);

        string? fullPath = null;
        string? temporaryPath = null;
        string? backupTemporaryPath = null;
        try
        {
            fullPath = Path.GetFullPath(path);
            var directory = Path.GetDirectoryName(fullPath);
            if (string.IsNullOrWhiteSpace(directory))
                return SaveFailure("Project directory could not be determined.");
            Directory.CreateDirectory(directory);
            project!.ModifiedUtc = DateTimeOffset.UtcNow;
            var json = JsonSerializer.Serialize(project, JsonOptions);
            var bytes = new UTF8Encoding(false).GetBytes(json);
            temporaryPath = fullPath + ".tmp-" + Guid.NewGuid().ToString("N");
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(flushToDisk: true);
            }

            string? backupPath = null;
            if (createBackup && File.Exists(fullPath))
            {
                backupPath = fullPath + ".bak";
                backupTemporaryPath = backupPath + ".tmp-" + Guid.NewGuid().ToString("N");
                File.Copy(fullPath!, backupTemporaryPath, overwrite: false);
                File.Move(backupTemporaryPath, backupPath, overwrite: true);
                backupTemporaryPath = null;
            }

            File.Move(temporaryPath, fullPath!, overwrite: true);
            temporaryPath = null;
            return new ProjectSaveResult(true, backupPath, Array.Empty<string>());
        }
        catch (UnauthorizedAccessException ex)
        {
            return SaveFailure("Access denied while saving project: " + ex.Message);
        }
        catch (IOException ex)
        {
            return SaveFailure("Project save failed; the original file was not intentionally replaced: " + ex.Message);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or NotSupportedException or InvalidOperationException or System.Security.SecurityException)
        {
            return SaveFailure("Project could not be serialized: " + ex.Message);
        }
        finally
        {
            TryDelete(temporaryPath);
            TryDelete(backupTemporaryPath);
        }
    }

    public static ProjectLoadResult LoadFromFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return LoadFailure("Project file path is required.");
        try
        {
            if (!File.Exists(path))
                return LoadFailure("Project file was not found: " + path);
            return LoadFromJson(File.ReadAllText(path, Encoding.UTF8));
        }
        catch (UnauthorizedAccessException ex)
        {
            return LoadFailure("Access denied while reading project: " + ex.Message);
        }
        catch (IOException ex)
        {
            return LoadFailure("Could not read project file: " + ex.Message);
        }
    }

    public static ProjectLoadResult LoadBackup(string? projectPath)
    {
        if (string.IsNullOrWhiteSpace(projectPath))
            return LoadFailure("Project file path is required.");
        return LoadFromFile(projectPath + ".bak");
    }

    public static ProjectLoadResult LoadFromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return LoadFailure("Project JSON is empty.");
        ProjectDocument? project;
        try
        {
            project = JsonSerializer.Deserialize<ProjectDocument>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            var location = ex.LineNumber is null ? string.Empty : $" (line {ex.LineNumber + 1})";
            return LoadFailure("Project JSON is invalid" + location + ": " + ex.Message);
        }
        catch (NotSupportedException ex)
        {
            return LoadFailure("Project format contains unsupported data: " + ex.Message);
        }

        if (project is null)
            return LoadFailure("Project document is empty.");
        if (project.SchemaVersion != CurrentSchemaVersion)
            return new ProjectLoadResult(null,
                new[] { $"Unsupported project schema version {project.SchemaVersion}; this build supports version {CurrentSchemaVersion}. The file was not modified." },
                IsUnsupportedVersion: true);

        var errors = Validate(project);
        return errors.Count == 0
            ? new ProjectLoadResult(project, Array.Empty<string>())
            : new ProjectLoadResult(null, errors);
    }

    public static IReadOnlyList<string> Validate(ProjectDocument? project)
    {
        var errors = new List<string>();
        if (project is null)
            return new[] { "Project document is empty." };
        if (project.SchemaVersion != CurrentSchemaVersion)
            errors.Add($"Project schemaVersion must be {CurrentSchemaVersion}.");
        if (project.Units is not ("mm" or "inch"))
            errors.Add("Project units must be 'mm' or 'inch'.");
        if (project.Grid is null || !double.IsFinite(project.Grid.Spacing) || project.Grid.Spacing <= 0)
            errors.Add("Grid spacing must be a finite positive number.");
        if (project.Shapes is null)
            errors.Add("Project shapes collection is required.");
        else
        {
            if (project.Shapes.Any(shape => shape is null || !DrawingDocument.IsValidShape(shape)))
                errors.Add("Project contains invalid drawing geometry.");
            if (!project.Shapes.Any(shape => shape is null) && project.Shapes.Select(shape => shape.Id).Distinct().Count() != project.Shapes.Count)
                errors.Add("Project contains duplicate shape IDs.");
        }

        if (project.Stock is not null)
        {
            ValidateOptionalDimension(project.Stock.Length, "stock.length", errors);
            ValidateOptionalDimension(project.Stock.Width, "stock.width", errors);
            ValidateOptionalDimension(project.Stock.Height, "stock.height", errors);
        }

        if (project.Tools is null)
            errors.Add("Project tools collection is required.");
        else
        {
            if (project.Tools.Any(tool => tool is null))
                errors.Add("Project contains an empty tool definition.");
            else
            {
                if (project.Tools.Select(tool => tool.Id).Distinct().Count() != project.Tools.Count)
                    errors.Add("Project contains duplicate tool IDs.");
                foreach (var tool in project.Tools)
                {
                    if (string.IsNullOrWhiteSpace(tool.Name) || string.IsNullOrWhiteSpace(tool.Type))
                        errors.Add("Every tool must have a name and type.");
                    if (!double.IsFinite(tool.Diameter) || tool.Diameter <= 0)
                        errors.Add($"Tool '{tool.Name}' must have a finite positive diameter.");
                    if (tool.Flutes < 1 || tool.Flutes > 16)
                        errors.Add($"Tool '{tool.Name}' flute count must be between 1 and 16.");
                    ValidateOptionalDimension(tool.CuttingLength, $"tool '{tool.Name}' cuttingLength", errors);
                }
            }
        }

        if (project.Operations is null)
            errors.Add("Project operations collection is required.");
        else
        {
            if (project.Operations.Any(operation => operation is null))
                errors.Add("Project contains an empty operation.");
            else
            {
                var toolIds = project.Tools?.Where(tool => tool is not null).Select(tool => tool.Id).ToHashSet() ?? new HashSet<Guid>();
                if (project.Operations.Select(operation => operation.Id).Distinct().Count() != project.Operations.Count)
                    errors.Add("Project contains duplicate operation IDs.");
                foreach (var operation in project.Operations)
                {
                    if (string.IsNullOrWhiteSpace(operation.Name) || string.IsNullOrWhiteSpace(operation.Type))
                        errors.Add("Every operation must have a name and type.");
                    if (operation.ToolId is Guid toolId && !toolIds.Contains(toolId))
                        errors.Add($"Operation '{operation.Name}' refers to a tool that does not exist.");
                    if (operation.Parameters is null || operation.Parameters.Any(parameter => !double.IsFinite(parameter.Value)))
                        errors.Add($"Operation '{operation.Name}' contains invalid numeric parameters.");
                }
            }
        }
        errors.AddRange(CamValidator.Validate(project).Errors);
        return errors;
    }

    private static void ValidateOptionalDimension(double? value, string name, ICollection<string> errors)
    {
        if (value is not null && (!double.IsFinite(value.Value) || value.Value <= 0))
            errors.Add($"{name} must be null or a finite positive number.");
    }

    private static ProjectSaveResult SaveFailure(string error) =>
        new(false, null, new[] { error });

    private static ProjectLoadResult LoadFailure(string error) =>
        new(null, new[] { error });

    private static void TryDelete(string? path)
    {
        if (path is null) return;
        try { if (File.Exists(path)) File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
