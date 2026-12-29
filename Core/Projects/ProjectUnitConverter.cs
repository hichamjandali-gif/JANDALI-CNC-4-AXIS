using System.Text.Json;

namespace JandaliCnc4Axis.Core.Projects;

public sealed record ProjectUnitConversionResult(ProjectDocument? Project, IReadOnlyList<string> Errors)
{
    public bool IsSuccess => Project is not null && Errors.Count == 0;
}

/// <summary>Creates a converted project copy; the source remains unchanged if conversion fails.</summary>
public static class ProjectUnitConverter
{
    public static ProjectUnitConversionResult Convert(ProjectDocument? source, string targetUnits)
    {
        if (source is null)
            return Failure("A project is required for unit conversion.");
        if (targetUnits is not ("mm" or "inch"))
            return Failure("Target units must be 'mm' or 'inch'.");
        if (source.Units is not ("mm" or "inch"))
            return Failure("Source project units are invalid.");

        var factor = source.Units == targetUnits ? 1.0 :
            source.Units == "mm" ? 1.0 / 25.4 : 25.4;
        ProjectDocument? converted;
        try
        {
            converted = JsonSerializer.Deserialize<ProjectDocument>(JsonSerializer.Serialize(source));
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return Failure("Could not create an isolated project copy: " + ex.Message);
        }
        if (converted is null)
            return Failure("Could not create an isolated project copy.");

        try
        {
            converted.Shapes = converted.Shapes.Select(shape => shape with
            {
                Start = shape.Start * factor,
                End = shape.End * factor
            }).ToList();
            converted.Grid.Spacing *= factor;
            if (converted.Stock is not null)
            {
                converted.Stock.Length = Scale(converted.Stock.Length, factor);
                converted.Stock.Width = Scale(converted.Stock.Width, factor);
                converted.Stock.Height = Scale(converted.Stock.Height, factor);
            }
            if (converted.Cam is not null)
            {
                converted.Cam.WorkOriginX = Scale(converted.Cam.WorkOriginX, factor);
                converted.Cam.WorkOriginY = Scale(converted.Cam.WorkOriginY, factor);
                converted.Cam.WorkOriginZ = Scale(converted.Cam.WorkOriginZ, factor);
                converted.Cam.ClearanceHeight = Scale(converted.Cam.ClearanceHeight, factor);
                converted.Cam.SafeHeight = Scale(converted.Cam.SafeHeight, factor);
            }
            foreach (var tool in converted.Tools)
            {
                tool.Diameter *= factor;
                tool.CuttingLength = Scale(tool.CuttingLength, factor);
                tool.CornerRadius *= factor;
                tool.FeedRate *= factor;
                tool.PlungeRate *= factor;
                tool.MaxStepDown *= factor;
                tool.MaxStepOver *= factor;
            }
            foreach (var operation in converted.Operations)
            {
                operation.Depth = Scale(operation.Depth, factor);
                operation.StepDown = Scale(operation.StepDown, factor);
                operation.StepOver = Scale(operation.StepOver, factor);
                operation.PeckDepth = Scale(operation.PeckDepth, factor);
                operation.StockToLeave = Scale(operation.StockToLeave, factor);
            }
            converted.Units = targetUnits;
            converted.ModifiedUtc = DateTimeOffset.UtcNow;
        }
        catch (Exception ex) when (ex is ArgumentException or OverflowException or NullReferenceException)
        {
            return Failure("Unit conversion could not be completed: " + ex.Message);
        }

        var errors = ProjectStore.Validate(converted);
        return errors.Count == 0
            ? new ProjectUnitConversionResult(converted, Array.Empty<string>())
            : new ProjectUnitConversionResult(null, errors);
    }

    private static double? Scale(double? value, double factor) =>
        value is null ? null : value.Value * factor;

    private static ProjectUnitConversionResult Failure(string error) =>
        new(null, new[] { error });
}
