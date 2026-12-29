using JandaliCnc4Axis.Core.Projects;

namespace JandaliCnc4Axis.Core.Cam;

/// <summary>
/// Coarse, controller-neutral voxel preview of remaining stock. It is a visualization aid only:
/// cutter geometry is approximated by a vertical cylinder and non-zero A-axis motion is not simulated.
/// </summary>
public sealed record StockRemovalPreviewResult(
    int GridX, int GridY, int GridZ,
    double OriginX, double OriginY, double TopZ,
    double StockLength, double StockWidth, double StockHeight,
    double CellSizeX, double CellSizeY, double CellSizeZ,
    bool[] RemainingMaterial, int RemovedVoxelCount,
    IReadOnlyList<string> Warnings, IReadOnlyList<string> Errors)
{
    public int TotalVoxelCount => RemainingMaterial.Length;
    public bool IsValid => Errors.Count == 0;
    public bool HasRemoval => RemovedVoxelCount > 0;
}

public static class StockRemovalSimulator
{
    private const double Epsilon = 1e-8;
    private const int MaximumVoxels = 250_000;
    private const int MaximumSamples = 500_000;

    public static StockRemovalPreviewResult Simulate(ProjectDocument? project,
        IReadOnlyList<GeneratedOperationToolpath>? toolpaths, int maximumGridResolution = 32)
    {
        var warnings = new List<string>();
        var errors = new List<string>();
        if (project?.Stock is not { Length: double length, Width: double width, Height: double height } ||
            project.Cam is not { WorkOriginX: double originX, WorkOriginY: double originY, WorkOriginZ: double topZ })
            return Empty(errors: new[] { "Explicit stock dimensions and work origin are required." });
        if (!double.IsFinite(length) || length <= 0 || !double.IsFinite(width) || width <= 0 ||
            !double.IsFinite(height) || height <= 0 || !double.IsFinite(originX) ||
            !double.IsFinite(originY) || !double.IsFinite(topZ))
            return Empty(errors: new[] { "Stock dimensions must be finite and positive and the work origin must be finite." });
        if (toolpaths is null || toolpaths.Count == 0)
            return Empty(warnings: new[] { "No generated toolpaths are available for stock-removal preview." });
        if (maximumGridResolution is < 8 or > 64)
            return Empty(errors: new[] { "Voxel grid resolution must be between 8 and 64 cells per longest stock dimension." });

        if (toolpaths.SelectMany(path => path.Moves).Any(move =>
                move.Position.A is double a && Math.Abs(a) > Epsilon))
            return Empty(warnings: new[]
            {
                "A-axis rotation is present. Stock-removal preview is currently limited to XYZ paths; no material was removed in this preview."
            });

        var longest = Math.Max(length, Math.Max(width, height));
        var gx = Math.Max(1, (int)Math.Ceiling(length / longest * maximumGridResolution));
        var gy = Math.Max(1, (int)Math.Ceiling(width / longest * maximumGridResolution));
        var gz = Math.Max(1, (int)Math.Ceiling(height / longest * maximumGridResolution));
        var total = checked(gx * gy * gz);
        if (total > MaximumVoxels)
            return Empty(errors: new[] { "Voxel grid exceeds the configured memory safety limit." });

        var dx = length / gx;
        var dy = width / gy;
        var dz = height / gz;
        var remaining = Enumerable.Repeat(true, total).ToArray();
        var operations = project.Operations.GroupBy(operation => operation.Id)
            .ToDictionary(group => group.Key, group => group.First());
        var tools = project.Tools.GroupBy(tool => tool.Id)
            .ToDictionary(group => group.Key, group => group.First());
        var removed = 0;
        var sampleCount = 0;
        var sampleStep = Math.Min(dx, Math.Min(dy, dz)) * 0.5;
        var warnedToolTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var path in toolpaths)
        {
            if (!operations.TryGetValue(path.OperationId, out var operation) ||
                operation.ToolId is not Guid toolId || !tools.TryGetValue(toolId, out var tool))
            {
                errors.Add($"Operation '{path.OperationName}' has no valid tool reference.");
                continue;
            }
            if (!double.IsFinite(tool.Diameter) || tool.Diameter <= 0 ||
                tool.CuttingLength is not double cuttingLength || !double.IsFinite(cuttingLength) || cuttingLength <= 0)
            {
                errors.Add($"Tool for operation '{path.OperationName}' needs positive diameter and cutting length.");
                continue;
            }
            if (tool.Type is not ("EndMill" or "FaceMill") && warnedToolTypes.Add(tool.Type))
                warnings.Add($"Tool type '{tool.Type}' is approximated as a flat cylindrical cutter for stock-removal preview.");

            ToolpathMove? previous = null;
            for (var index = 0; index < path.Moves.Count; index++)
            {
                var current = path.Moves[index];
                if (!Finite(current.Position))
                {
                    errors.Add($"Operation '{path.OperationName}' contains a non-finite move at segment {index}.");
                    previous = current;
                    continue;
                }

                if (previous is not null && IsCutting(current.Kind))
                {
                    if (!InsideStockXY(previous.Position, current.Position, originX, originY, length, width))
                    {
                        errors.Add($"Operation '{path.OperationName}' has a cutting segment outside the stock XY bounds.");
                        previous = current;
                        continue;
                    }
                    if (previous.Position.Z < topZ - height - Epsilon || current.Position.Z < topZ - height - Epsilon)
                    {
                        errors.Add($"Operation '{path.OperationName}' cuts below the stock bottom.");
                        previous = current;
                        continue;
                    }

                    var points = SampleSegment(previous.Position, current.Position, current.ArcCenter,
                        current.ArcClockwise, sampleStep, errors, path.OperationName, index);
                    foreach (var point in points)
                    {
                        if (point.X < originX - Epsilon || point.X > originX + length + Epsilon ||
                            point.Y < originY - Epsilon || point.Y > originY + width + Epsilon)
                        {
                            errors.Add($"Operation '{path.OperationName}' has an arc sample outside the stock XY bounds.");
                            break;
                        }
                        sampleCount++;
                        if (sampleCount > MaximumSamples)
                        {
                            errors.Add("Stock-removal preview exceeded the maximum path-sampling limit.");
                            break;
                        }
                        removed += RemoveAt(point, tool.Diameter / 2, cuttingLength,
                            originX, originY, topZ, length, width, height,
                            gx, gy, gz, dx, dy, dz, remaining);
                    }
                }
                previous = current;
                if (errors.Count > 0) break;
            }
            if (errors.Count > 0) break;
        }

        if (errors.Count > 0)
            return Build(remaining: Enumerable.Repeat(true, total).ToArray(), removedCount: 0,
                warnings, errors);
        if (removed == 0)
            warnings.Add("No stock voxels intersected the supplied cutting moves; the original stock remains visible.");

        return Build(remaining, removed, warnings, errors);

        StockRemovalPreviewResult Build(bool[] remaining, int removedCount,
            IReadOnlyList<string> resultWarnings, IReadOnlyList<string> resultErrors) =>
            new(gx, gy, gz, originX, originY, topZ, length, width, height,
                dx, dy, dz, remaining, removedCount, resultWarnings.ToArray(), resultErrors.ToArray());

        StockRemovalPreviewResult Empty(IReadOnlyList<string>? warnings = null, IReadOnlyList<string>? errors = null)
        {
            var empty = Array.Empty<bool>();
            return new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, empty, 0,
                warnings ?? Array.Empty<string>(), errors ?? Array.Empty<string>());
        }
    }

    private static bool IsCutting(ToolpathMoveKind kind) =>
        kind is ToolpathMoveKind.Cutting or ToolpathMoveKind.LeadIn or ToolpathMoveKind.LeadOut;

    private static bool Finite(ToolpathPosition p) =>
        double.IsFinite(p.X) && double.IsFinite(p.Y) && double.IsFinite(p.Z) &&
        (!p.A.HasValue || double.IsFinite(p.A.Value));

    private static bool InsideStockXY(ToolpathPosition a, ToolpathPosition b,
        double originX, double originY, double length, double width) =>
        a.X >= originX - Epsilon && a.X <= originX + length + Epsilon &&
        b.X >= originX - Epsilon && b.X <= originX + length + Epsilon &&
        a.Y >= originY - Epsilon && a.Y <= originY + width + Epsilon &&
        b.Y >= originY - Epsilon && b.Y <= originY + width + Epsilon;

    private static IReadOnlyList<ToolpathPosition> SampleSegment(ToolpathPosition start,
        ToolpathPosition end, ToolpathPosition? arcCenter, bool clockwise, double step,
        List<string> errors, string operationName, int segmentIndex)
    {
        if (arcCenter is null)
        {
            var dx = end.X - start.X;
            var dy = end.Y - start.Y;
            var dz = end.Z - start.Z;
            var linearDistance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            var linearCount = Math.Max(1, (int)Math.Ceiling(linearDistance / step));
            if (linearCount + 1 > MaximumSamples)
            {
                errors.Add($"Operation '{operationName}' exceeds the path-sampling limit at segment {segmentIndex}.");
                return Array.Empty<ToolpathPosition>();
            }
            return Enumerable.Range(0, linearCount + 1).Select(i =>
            {
                var t = (double)i / linearCount;
                return new ToolpathPosition(start.X + dx * t, start.Y + dy * t,
                    start.Z + dz * t, 0);
            }).ToArray();
        }

        var sx = start.X - arcCenter.X;
        var sy = start.Y - arcCenter.Y;
        var ex = end.X - arcCenter.X;
        var ey = end.Y - arcCenter.Y;
        var r0 = Math.Sqrt(sx * sx + sy * sy);
        var r1 = Math.Sqrt(ex * ex + ey * ey);
        if (!Finite(arcCenter) || r0 <= Epsilon || Math.Abs(r0 - r1) > Math.Max(Epsilon, r0 * 1e-5))
        {
            errors.Add($"Operation '{operationName}' has invalid arc geometry at segment {segmentIndex}.");
            return Array.Empty<ToolpathPosition>();
        }

        var startAngle = Math.Atan2(sy, sx);
        var endAngle = Math.Atan2(ey, ex);
        var sweep = endAngle - startAngle;
        if (clockwise)
        {
            while (sweep >= 0) sweep -= 2 * Math.PI;
        }
        else
        {
            while (sweep <= 0) sweep += 2 * Math.PI;
        }
        var arcLength = Math.Abs(sweep) * r0;
        var dzTotal = end.Z - start.Z;
        var arcDistance = Math.Sqrt(arcLength * arcLength + dzTotal * dzTotal);
        var arcCount = Math.Max(1, (int)Math.Ceiling(arcDistance / step));
        if (arcCount + 1 > MaximumSamples)
        {
            errors.Add($"Operation '{operationName}' exceeds the path-sampling limit at segment {segmentIndex}.");
            return Array.Empty<ToolpathPosition>();
        }
        return Enumerable.Range(0, arcCount + 1).Select(i =>
        {
            var t = (double)i / arcCount;
            var angle = startAngle + sweep * t;
            return new ToolpathPosition(arcCenter.X + Math.Cos(angle) * r0,
                arcCenter.Y + Math.Sin(angle) * r0, start.Z + dzTotal * t, 0);
        }).ToArray();
    }

    private static int RemoveAt(ToolpathPosition tip, double cutterRadius, double cuttingLength,
        double originX, double originY, double topZ, double stockLength, double stockWidth, double stockHeight,
        int gx, int gy, int gz, double dx, double dy, double dz, bool[] remaining)
    {
        var cellRadius = Math.Sqrt(dx * dx + dy * dy) * 0.5;
        var radius = cutterRadius + cellRadius;
        var minI = Math.Clamp((int)Math.Floor((tip.X - radius - originX) / dx), 0, gx - 1);
        var maxI = Math.Clamp((int)Math.Floor((tip.X + radius - originX) / dx), 0, gx - 1);
        var minJ = Math.Clamp((int)Math.Floor((tip.Y - radius - originY) / dy), 0, gy - 1);
        var maxJ = Math.Clamp((int)Math.Floor((tip.Y + radius - originY) / dy), 0, gy - 1);
        var bottomZ = topZ - stockHeight;
        var low = Math.Max(bottomZ, tip.Z - dz * 0.5);
        var high = Math.Min(topZ, tip.Z + cuttingLength + dz * 0.5);
        if (high < bottomZ || low > topZ || low > high) return 0;
        var minK = Math.Clamp((int)Math.Floor((low - bottomZ) / dz), 0, gz - 1);
        var maxK = Math.Clamp((int)Math.Floor((high - bottomZ) / dz), 0, gz - 1);
        var removed = 0;
        var radiusSquared = radius * radius;
        for (var k = minK; k <= maxK; k++)
        for (var j = minJ; j <= maxJ; j++)
        for (var i = minI; i <= maxI; i++)
        {
            var cx = originX + (i + 0.5) * dx;
            var cy = originY + (j + 0.5) * dy;
            var cz = bottomZ + (k + 0.5) * dz;
            var ox = cx - tip.X;
            var oy = cy - tip.Y;
            if (ox * ox + oy * oy > radiusSquared) continue;
            if (cz < tip.Z - dz * 0.5 || cz > tip.Z + cuttingLength + dz * 0.5) continue;
            var index = (k * gy + j) * gx + i;
            if (!remaining[index]) continue;
            remaining[index] = false;
            removed++;
        }
        return removed;
    }
}
