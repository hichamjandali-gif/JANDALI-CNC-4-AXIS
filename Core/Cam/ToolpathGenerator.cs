using JandaliCnc4Axis.Core.Drawing;
using JandaliCnc4Axis.Core.Projects;

namespace JandaliCnc4Axis.Core.Cam;

public enum ToolpathMoveKind { Rapid, LeadIn, Cutting, LeadOut, Retract }

/// <summary>Controller-neutral axis position. A is optional and is never inferred.</summary>
public sealed record ToolpathPosition(double X, double Y, double Z, double? A = null);

public sealed record ToolpathMove(ToolpathMoveKind Kind, ToolpathPosition Position, double FeedRate, ToolpathPosition? ArcCenter = null, bool ArcClockwise = false);

public sealed record GeneratedOperationToolpath(Guid OperationId, string OperationName,
    IReadOnlyList<ToolpathMove> Moves);

public sealed record ToolpathGenerationResult(IReadOnlyList<GeneratedOperationToolpath> Toolpaths,
    IReadOnlyList<string> Errors)
{
    public bool IsValid => Errors.Count == 0;
    public int MoveCount => Toolpaths.Sum(path => path.Moves.Count);
}

/// <summary>
/// Pure, deterministic toolpath planning. It emits coordinates only: no controller, G-code,
/// spindle, motor, or hardware APIs are referenced. A is included only when explicitly supplied.
/// XY paths follow drawing geometry as programmed centerlines; cutter compensation is not implied.
/// </summary>
public static class ToolpathGenerator
{
    private const int CircleSegments = 96;
    private const int ArcMinimumSegments = 12;
    private const int MaximumMoves = 250_000;
    private const double Epsilon = 1e-8;

    public static ToolpathGenerationResult Generate(ProjectDocument? project, double? aAxisAngleDegrees = null,
        double? aAxisMinimumDegrees = null, double? aAxisMaximumDegrees = null)
    {
        var errors = new List<string>();
        var paths = new List<GeneratedOperationToolpath>();
        if (project is null)
            return new ToolpathGenerationResult(paths, new[] { "Project is required." });

        var validation = CamValidator.Validate(project);
        if (!validation.IsValid)
            return new ToolpathGenerationResult(paths, validation.Errors);

        if (aAxisAngleDegrees is double a)
        {
            if (!double.IsFinite(a)) errors.Add("A-axis angle must be finite.");
            if (aAxisMinimumDegrees is double min && (!double.IsFinite(min) || a < min))
                errors.Add("A-axis angle is below the configured rotary limit.");
            if (aAxisMaximumDegrees is double max && (!double.IsFinite(max) || a > max))
                errors.Add("A-axis angle is above the configured rotary limit.");
            if (aAxisMinimumDegrees is double lower && aAxisMaximumDegrees is double upper && lower > upper)
                errors.Add("A-axis limits are invalid.");
        }
        else if (aAxisMinimumDegrees is not null || aAxisMaximumDegrees is not null)
            errors.Add("A-axis limits cannot be used without an explicit A-axis angle.");
        if (errors.Count > 0) return new ToolpathGenerationResult(paths, errors);

        var stock = project.Stock!;
        var setup = project.Cam!;
        var minX = setup.WorkOriginX!.Value;
        var minY = setup.WorkOriginY!.Value;
        var maxX = minX + stock.Length!.Value;
        var maxY = minY + stock.Width!.Value;
        var topZ = setup.WorkOriginZ!.Value;
        var stockHeight = stock.Height.GetValueOrDefault();
        var safeZ = topZ + setup.SafeHeight!.Value;
        var clearanceZ = topZ + setup.ClearanceHeight!.Value;
        var toolMap = project.Tools.GroupBy(tool => tool.Id).ToDictionary(group => group.Key, group => group.First());

        foreach (var operation in CamValidator.GetEnabledOperationsInOrder(project))
        {
            var tool = toolMap[operation.ToolId!.Value];
            var moves = new List<ToolpathMove>();
            var type = Enum.Parse<CamOperationType>(operation.Type, true);
            var depthPasses = CamValidator.CalculateDepthPasses(operation.Depth!.Value, operation.StepDown!.Value);
            var feed = tool.FeedRate;
            var plunge = tool.PlungeRate;
            var aValue = aAxisAngleDegrees;

            void Add(ToolpathMoveKind kind, double x, double y, double z, double rate,
                Point2D? arcCenter = null, bool arcClockwise = false)
            {
                if (moves.Count >= MaximumMoves)
                    throw new InvalidOperationException("Generated move count exceeds the safety limit.");
                var p = new ToolpathPosition(x, y, z, aValue);
                if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z))
                    throw new InvalidOperationException("Generated path contains a non-finite coordinate.");
                if (x < minX - Epsilon || x > maxX + Epsilon || y < minY - Epsilon || y > maxY + Epsilon)
                    throw new InvalidOperationException($"Operation '{operation.Name}' generates a move outside the defined stock XY bounds.");
                if (z < topZ - stockHeight - Epsilon || z > safeZ + Epsilon)
                    throw new InvalidOperationException($"Operation '{operation.Name}' generates a move outside the defined stock Z bounds.");
                ToolpathPosition? center = null;
                if (arcCenter is Point2D centerPoint)
                {
                    if (!double.IsFinite(centerPoint.X) || !double.IsFinite(centerPoint.Y))
                        throw new InvalidOperationException("Arc center must contain finite coordinates.");
                    center = new ToolpathPosition(centerPoint.X, centerPoint.Y, z, aValue);
                }
                moves.Add(new ToolpathMove(kind, p, rate, center, arcClockwise));
            }

            void Retract(double x, double y)
            {
                Add(ToolpathMoveKind.Retract, x, y, safeZ, plunge);
            }

            try
            {
                switch (type)
                {
                    case CamOperationType.Profile:
                    {
                        var shape = GetSelectedShape(project, operation);
                        var contour = SampleShape(shape);
                        if (contour.Count < 2) throw new InvalidOperationException("Profile geometry is empty.");
                        foreach (var depth in depthPasses)
                        {
                            var first = contour[0];
                            var last = contour[^1];
                            var lead = operation.Parameters.TryGetValue("LeadLength", out var leadValue) ? leadValue : 0;
                            if (!double.IsFinite(lead) || lead < 0)
                                throw new InvalidOperationException("LeadLength must be finite and zero or positive.");
                            var entry = first;
                            var exit = last;
                            if (lead > Epsilon)
                            {
                                entry = Extend(first, contour[1], -lead);
                                exit = Extend(last, contour[^2], -lead);
                            }
                            Add(ToolpathMoveKind.Rapid, entry.X, entry.Y, safeZ, feed);
                            Add(ToolpathMoveKind.Rapid, entry.X, entry.Y, clearanceZ, feed);
                            Add(ToolpathMoveKind.Cutting, entry.X, entry.Y, topZ - depth, plunge);
                            if (lead > Epsilon)
                                Add(ToolpathMoveKind.LeadIn, first.X, first.Y, topZ - depth, feed);
                            var profileArcCenter = shape.Type is DrawingShapeType.Circle or DrawingShapeType.Arc
                                ? shape.Center : (Point2D?)null;
                            for (var i = 1; i < contour.Count; i++)
                                Add(ToolpathMoveKind.Cutting, contour[i].X, contour[i].Y, topZ - depth, feed,
                                    profileArcCenter, arcClockwise: false);
                            if (lead > Epsilon)
                                Add(ToolpathMoveKind.LeadOut, exit.X, exit.Y, topZ - depth, feed);
                            Retract(exit.X, exit.Y);
                        }
                        break;
                    }
                    case CamOperationType.Pocket:
                    {
                        var shape = GetSelectedShape(project, operation);
                        var lanes = BuildPocketLanes(shape, operation.StepOver!.Value, tool.Diameter);
                        if (lanes.Count == 0) throw new InvalidOperationException("Pocket geometry is unsupported or too small for the selected tool.");
                        foreach (var depth in depthPasses)
                        foreach (var (lane, laneIndex) in lanes.Select((lane, index) => (lane, index)))
                        {
                            Add(ToolpathMoveKind.Rapid, lane[0].X, lane[0].Y, safeZ, feed);
                            Add(ToolpathMoveKind.Rapid, lane[0].X, lane[0].Y, clearanceZ, feed);
                            Add(ToolpathMoveKind.Cutting, lane[0].X, lane[0].Y, topZ - depth, plunge);
                            var pocketArcCenter = shape.Type == DrawingShapeType.Circle ? shape.Center : (Point2D?)null;
                            for (var i = 1; i < lane.Count; i++)
                                Add(ToolpathMoveKind.Cutting, lane[i].X, lane[i].Y, topZ - depth, feed,
                                    pocketArcCenter, arcClockwise: laneIndex % 2 == 1);
                            Retract(lane[^1].X, lane[^1].Y);
                        }
                        break;
                    }
                    case CamOperationType.Drilling:
                    {
                        var x = GetRequiredParameter(operation, "X");
                        var y = GetRequiredParameter(operation, "Y");
                        foreach (var depth in CamValidator.CalculateDepthPasses(operation.Depth!.Value, operation.PeckDepth!.Value))
                        {
                            Add(ToolpathMoveKind.Rapid, x, y, safeZ, feed);
                            Add(ToolpathMoveKind.Rapid, x, y, clearanceZ, feed);
                            Add(ToolpathMoveKind.Cutting, x, y, topZ - depth, plunge);
                            Retract(x, y);
                        }
                        break;
                    }
                    case CamOperationType.Facing:
                    {
                        var step = operation.StepOver!.Value;
                        var x0 = minX + tool.Diameter / 2;
                        var x1 = maxX - tool.Diameter / 2;
                        var y0 = minY + tool.Diameter / 2;
                        var y1 = maxY - tool.Diameter / 2;
                        if (x1 < x0 || y1 < y0) throw new InvalidOperationException("Stock is too small for the selected facing tool.");
                        var row = 0;
                        for (var y = y0; y <= y1 + Epsilon; y += step, row++)
                        {
                            var start = row % 2 == 0 ? x0 : x1;
                            var end = row % 2 == 0 ? x1 : x0;
                            foreach (var depth in depthPasses)
                            {
                                Add(ToolpathMoveKind.Rapid, start, y, safeZ, feed);
                                Add(ToolpathMoveKind.Rapid, start, y, clearanceZ, feed);
                                Add(ToolpathMoveKind.Cutting, start, y, topZ - depth, plunge);
                                Add(ToolpathMoveKind.Cutting, end, y, topZ - depth, feed);
                                Retract(end, y);
                            }
                            if (row > 10000) throw new InvalidOperationException("Facing lane count exceeds the safety limit.");
                        }
                        break;
                    }
                }
                paths.Add(new GeneratedOperationToolpath(operation.Id, operation.Name, moves.ToArray()));
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentOutOfRangeException or KeyNotFoundException)
            {
                errors.Add(ex.Message);
                break;
            }
        }

        return new ToolpathGenerationResult(paths, errors);
    }

    private static Point2D Extend(Point2D point, Point2D toward, double distance)
    {
        var dx = toward.X - point.X;
        var dy = toward.Y - point.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length <= Epsilon) throw new InvalidOperationException("Cannot create lead-in/out from a zero-length segment.");
        return new Point2D(point.X + dx / length * distance, point.Y + dy / length * distance);
    }

    private static double GetRequiredParameter(ProjectOperation operation, string name)
    {
        if (!operation.Parameters.TryGetValue(name, out var value) || !double.IsFinite(value))
            throw new InvalidOperationException($"Drilling operation '{operation.Name}' requires an explicit finite {name} parameter.");
        return value;
    }

    private static DrawingShape GetSelectedShape(ProjectDocument project, ProjectOperation operation)
    {
        if (!operation.Parameters.TryGetValue("ShapeIndex", out var raw) || !double.IsFinite(raw) ||
            raw < 0 || raw != Math.Truncate(raw) || raw >= project.Shapes.Count)
            throw new InvalidOperationException($"Operation '{operation.Name}' requires a valid ShapeIndex parameter.");
        return project.Shapes[(int)raw];
    }

    private static List<Point2D> SampleShape(DrawingShape shape)
    {
        if (!DrawingDocument.IsValidShape(shape)) throw new InvalidOperationException("Selected drawing shape is invalid.");
        switch (shape.Type)
        {
            case DrawingShapeType.Line:
                return new() { shape.Start, shape.End };
            case DrawingShapeType.Rectangle:
            {
                var center = shape.Center;
                var corners = new[]
                {
                    new Point2D(Math.Min(shape.Start.X, shape.End.X), Math.Min(shape.Start.Y, shape.End.Y)),
                    new Point2D(Math.Max(shape.Start.X, shape.End.X), Math.Min(shape.Start.Y, shape.End.Y)),
                    new Point2D(Math.Max(shape.Start.X, shape.End.X), Math.Max(shape.Start.Y, shape.End.Y)),
                    new Point2D(Math.Min(shape.Start.X, shape.End.X), Math.Max(shape.Start.Y, shape.End.Y))
                };
                var result = corners.Select(point => DrawingShape.RotatePoint(point, center, shape.RotationDegrees)).ToList();
                result.Add(result[0]);
                return result;
            }
            case DrawingShapeType.Circle:
            {
                var radius = shape.Radius;
                return Enumerable.Range(0, CircleSegments + 1)
                    .Select(i => new Point2D(shape.Start.X + radius * Math.Cos(i * 2 * Math.PI / CircleSegments),
                        shape.Start.Y + radius * Math.Sin(i * 2 * Math.PI / CircleSegments))).ToList();
            }
            case DrawingShapeType.Arc:
            {
                var radius = shape.Radius;
                var start = Math.Atan2(shape.End.Y - shape.Start.Y, shape.End.X - shape.Start.X) + shape.RotationDegrees * Math.PI / 180;
                var count = Math.Max(ArcMinimumSegments, (int)Math.Ceiling(CircleSegments * shape.SweepAngleDegrees / 360));
                return Enumerable.Range(0, count + 1)
                    .Select(i => new Point2D(shape.Start.X + radius * Math.Cos(start + i * shape.SweepAngleDegrees * Math.PI / 180 / count),
                        shape.Start.Y + radius * Math.Sin(start + i * shape.SweepAngleDegrees * Math.PI / 180 / count))).ToList();
            }
            default: throw new InvalidOperationException("Unsupported drawing geometry.");
        }
    }

    private static List<List<Point2D>> BuildPocketLanes(DrawingShape shape, double stepOver, double toolDiameter)
    {
        if (shape.Type == DrawingShapeType.Rectangle)
        {
            var minX = Math.Min(shape.Start.X, shape.End.X) + toolDiameter / 2;
            var maxX = Math.Max(shape.Start.X, shape.End.X) - toolDiameter / 2;
            var minY = Math.Min(shape.Start.Y, shape.End.Y) + toolDiameter / 2;
            var maxY = Math.Max(shape.Start.Y, shape.End.Y) - toolDiameter / 2;
            if (maxX < minX || maxY < minY) return new();
            var lanes = new List<List<Point2D>>();
            var index = 0;
            for (var y = minY; y <= maxY + Epsilon; y += stepOver, index++)
            {
                lanes.Add(index % 2 == 0
                    ? new() { DrawingShape.RotatePoint(new(minX, y), shape.Center, shape.RotationDegrees), DrawingShape.RotatePoint(new(maxX, y), shape.Center, shape.RotationDegrees) }
                    : new() { DrawingShape.RotatePoint(new(maxX, y), shape.Center, shape.RotationDegrees), DrawingShape.RotatePoint(new(minX, y), shape.Center, shape.RotationDegrees) });
                if (index > 10000) throw new InvalidOperationException("Pocket lane count exceeds the safety limit.");
            }
            return lanes;
        }
        if (shape.Type == DrawingShapeType.Circle)
        {
            var radius = shape.Radius - toolDiameter / 2;
            if (radius <= 0) return new();
            var lanes = new List<List<Point2D>>();
            var ring = 0;
            for (var r = radius; r > Epsilon; r -= stepOver, ring++)
            {
                var points = Enumerable.Range(0, CircleSegments + 1)
                    .Select(i => new Point2D(shape.Start.X + r * Math.Cos(i * 2 * Math.PI / CircleSegments),
                        shape.Start.Y + r * Math.Sin(i * 2 * Math.PI / CircleSegments))).ToList();
                if (ring % 2 == 1) points.Reverse();
                lanes.Add(points);
                if (ring > 10000) throw new InvalidOperationException("Pocket ring count exceeds the safety limit.");
            }
            return lanes;
        }
        throw new InvalidOperationException("Pocket supports only rectangle and circle boundaries in this phase.");
    }
}
