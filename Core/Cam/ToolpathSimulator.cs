using JandaliCnc4Axis.Core.Projects;

namespace JandaliCnc4Axis.Core.Cam;

public enum SimulationSeverity { Pass, Warning, Error }

public sealed record SimulationFinding(SimulationSeverity Severity, string Code, string Message,
    Guid? OperationId = null, int? SegmentIndex = null);

public sealed record SimulationFrame(int SegmentIndex, int StepIndex, int StepCount,
    ToolpathPosition Position, double ElapsedSeconds, double FeedDistance, double RapidDistance, Guid? OperationId = null);

public sealed record SimulationAxisLimits(double? Minimum, double? Maximum)
{
    public bool IsConfigured => Minimum.HasValue && Maximum.HasValue &&
        double.IsFinite(Minimum.Value) && double.IsFinite(Maximum.Value) && Minimum.Value <= Maximum.Value;
    public bool Contains(double value) => IsConfigured &&
        value >= Minimum!.Value - 1e-8 && value <= Maximum!.Value + 1e-8;
}

public sealed class ToolpathSimulationOptions
{
    public double RapidRate { get; init; } = 3000;
    public double MaximumInterpolationStep { get; init; } = 1;
    public double MaximumRotaryInterpolationDegrees { get; init; } = 1;
    public double? HolderDiameter { get; init; }
    public double? HolderLength { get; init; }
    public double? ToolStickout { get; init; }
    public SimulationAxisLimits? XLimits { get; init; }
    public SimulationAxisLimits? YLimits { get; init; }
    public SimulationAxisLimits? ZLimits { get; init; }
    public SimulationAxisLimits? ALimits { get; init; }
    public double RapidARateDegreesPerMinute { get; init; } = 360;
    public double FeedARateDegreesPerMinute { get; init; } = 90;
}

public sealed record ToolpathVerificationReport(IReadOnlyList<SimulationFinding> Findings)
{
    public bool HasErrors => Findings.Any(x => x.Severity == SimulationSeverity.Error);
    public bool HasWarnings => Findings.Any(x => x.Severity == SimulationSeverity.Warning);
    public bool IsSafeToReview => !HasErrors;
    public SimulationSeverity Overall => HasErrors ? SimulationSeverity.Error :
        HasWarnings ? SimulationSeverity.Warning : SimulationSeverity.Pass;
}

public sealed record ToolpathSimulationResult(IReadOnlyList<SimulationFrame> Frames,
    ToolpathVerificationReport Verification, double FeedDistance, double RapidDistance,
    double FeedTimeSeconds, double RapidTimeSeconds, double TotalTimeSeconds,
    double RotaryTravelDegrees, string VerifiedToolpathFingerprint = "", string VerifiedProjectFingerprint = "")
{
    public bool IsValid => Verification.IsSafeToReview;
}

public static class ToolpathSimulator
{
    private const double Epsilon = 1e-8;

    public static ToolpathSimulationResult Simulate(ProjectDocument? project,
        IReadOnlyList<GeneratedOperationToolpath>? toolpaths, ToolpathSimulationOptions? options = null)
    {
        options ??= new ToolpathSimulationOptions();
        var findings = new List<SimulationFinding>();
        var frames = new List<SimulationFrame>();
        double feedDistance = 0, rapidDistance = 0, feedTime = 0, rapidTime = 0, rotary = 0, elapsed = 0;

        if (project is null || toolpaths is null)
        {
            findings.Add(new(SimulationSeverity.Error, "INPUT_REQUIRED", "Project and generated toolpaths are required."));
            return Result();
        }
        if (!double.IsFinite(options.RapidRate) || options.RapidRate <= 0 ||
            !double.IsFinite(options.MaximumInterpolationStep) || options.MaximumInterpolationStep <= 0 ||
            !double.IsFinite(options.MaximumRotaryInterpolationDegrees) || options.MaximumRotaryInterpolationDegrees <= 0 ||
            !double.IsFinite(options.RapidARateDegreesPerMinute) || options.RapidARateDegreesPerMinute <= 0 ||
            !double.IsFinite(options.FeedARateDegreesPerMinute) || options.FeedARateDegreesPerMinute <= 0)
        {
            findings.Add(new(SimulationSeverity.Error, "INVALID_SIMULATION_OPTIONS", "Simulation rates and interpolation step must be finite and positive."));
            return Result();
        }
        var stock = project.Stock;
        var cam = project.Cam;
        if (stock is null || stock.Length is not double stockLength || stock.Width is not double stockWidth ||
            stock.Height is not double stockHeight || cam is null || cam.WorkOriginX is not double originX ||
            cam.WorkOriginY is not double originY || cam.WorkOriginZ is not double originZ)
        {
            findings.Add(new(SimulationSeverity.Error, "STOCK_SETUP_REQUIRED", "Explicit stock dimensions and work origin are required for swept-volume verification."));
            return Result();
        }

        if (!double.IsFinite(stockLength) || stockLength <= 0 || !double.IsFinite(stockWidth) || stockWidth <= 0 ||
            !double.IsFinite(stockHeight) || stockHeight <= 0 ||
            !double.IsFinite(originX) || !double.IsFinite(originY) || !double.IsFinite(originZ))
        {
            findings.Add(new(SimulationSeverity.Error, "INVALID_STOCK_SETUP", "Stock dimensions must be finite and positive and work-origin coordinates must be finite."));
            return Result();
        }

        var camValidation = CamValidator.Validate(project);
        if (!camValidation.IsValid)
        {
            foreach (var error in camValidation.Errors)
                findings.Add(new(SimulationSeverity.Error, "CAM_SETUP_INVALID", error));
            return Result();
        }

        var tools = project.Tools.ToDictionary(t => t.Id);
        var operations = project.Operations.ToDictionary(o => o.Id);
        if (!IsValidOptionalPositive(options.HolderDiameter) || !IsValidOptionalPositive(options.HolderLength) ||
            !IsValidOptionalPositive(options.ToolStickout))
        {
            findings.Add(new(SimulationSeverity.Error, "INVALID_HOLDER_GEOMETRY", "Holder dimensions must be finite and positive; holder offset must be finite and non-negative."));
            return Result();
        }
        if (options.HolderDiameter.HasValue != options.HolderLength.HasValue)
            findings.Add(new(SimulationSeverity.Error, "INCOMPLETE_HOLDER_GEOMETRY", "Holder diameter and length must be supplied together."));
        if (options.HolderDiameter.HasValue && !options.ToolStickout.HasValue)
            findings.Add(new(SimulationSeverity.Error, "TOOL_STICKOUT_REQUIRED", "Explicit tool stickout is required when holder geometry is supplied."));
        if (!options.HolderDiameter.HasValue && options.ToolStickout.HasValue)
            findings.Add(new(SimulationSeverity.Warning, "HOLDER_NOT_DEFINED", "Tool stickout is set but holder geometry is missing; holder collision cannot be verified."));
        if (!options.HolderDiameter.HasValue)
            findings.Add(new(SimulationSeverity.Warning, "HOLDER_NOT_DEFINED", "Holder/collet collision cannot be verified because holder diameter and length were not supplied."));
        CheckLimitConfiguration(options, findings, toolpaths.Any(p => p.Moves.Any(m => m.Position.A.HasValue)));

        foreach (var path in toolpaths)
        {
            if (!operations.TryGetValue(path.OperationId, out var operation) || operation.ToolId is not Guid toolId ||
                !tools.TryGetValue(toolId, out var tool))
            {
                findings.Add(new(SimulationSeverity.Error, "TOOL_REFERENCE_MISSING", "Toolpath operation or its cutting tool is missing.", path.OperationId));
                continue;
            }
            if (!double.IsFinite(tool.Diameter) || tool.Diameter <= 0 ||
                tool.CuttingLength is not double fluteLength || !double.IsFinite(fluteLength) || fluteLength <= 0)
            {
                findings.Add(new(SimulationSeverity.Error, "TOOL_GEOMETRY_REQUIRED", "Positive tool diameter and cutting/flute length are required.", path.OperationId));
                continue;
            }

            if (options.ToolStickout is double stickout && stickout + Epsilon < fluteLength)
                findings.Add(new(SimulationSeverity.Error, "TOOL_STICKOUT_SHORTER_THAN_FLUTE", "Tool stickout cannot be shorter than the configured cutting/flute length.", path.OperationId));
            var radius = tool.Diameter / 2;
            for (var i = 0; i < path.Moves.Count; i++)
            {
                var current = path.Moves[i];
                if (!Finite(current.Position) || !double.IsFinite(current.FeedRate) || current.FeedRate <= 0)
                {
                    findings.Add(new(SimulationSeverity.Error, "INVALID_MOVE", "Toolpath contains a non-finite position or non-positive feed rate.", path.OperationId, i));
                    continue;
                }
                if (current.ArcCenter is ToolpathPosition arcCenter &&
                    (!double.IsFinite(arcCenter.X) || !double.IsFinite(arcCenter.Y)))
                {
                    findings.Add(new(SimulationSeverity.Error, "ARC_METADATA_INVALID",
                        "Arc center coordinates must be finite.", path.OperationId, i));
                    continue;
                }
                CheckPointLimits(current.Position, options, findings, path.OperationId, i);
                CheckToolEnvelope(current.Position, radius, fluteLength, options, originX, originY,
                    originZ, stockLength, stockWidth, stockHeight, current.Kind, findings, path.OperationId, i);

                if (i == 0) continue;
                var previous = path.Moves[i - 1];
                var dx = current.Position.X - previous.Position.X;
                var dy = current.Position.Y - previous.Position.Y;
                var dz = current.Position.Z - previous.Position.Z;
                var da = (current.Position.A ?? 0) - (previous.Position.A ?? 0);
                if (previous.Position.A.HasValue != current.Position.A.HasValue)
                {
                    findings.Add(new(SimulationSeverity.Error, "INCONSISTENT_A_AXIS", "A-axis must be present on both ends of a segment or neither.", path.OperationId, i));
                    continue;
                }

                var linearDistance = current.ArcCenter is null
                    ? Math.Sqrt(dx * dx + dy * dy + dz * dz)
                    : Math.Sqrt(Math.Pow(ArcLength(previous.Position, current.Position, current.ArcCenter, current.ArcClockwise), 2) + dz * dz);
                var rotaryDistance = Math.Abs(da);
                var isRapid = current.Kind == ToolpathMoveKind.Rapid;
                var rate = isRapid ? options.RapidRate : current.FeedRate;
                var linearSeconds = linearDistance / rate * 60;
                var angularRate = isRapid ? options.RapidARateDegreesPerMinute : options.FeedARateDegreesPerMinute;
                var angularSeconds = rotaryDistance / angularRate * 60;
                var seconds = Math.Max(linearSeconds, angularSeconds);
                if (isRapid) { rapidDistance += linearDistance; rapidTime += seconds; }
                else { feedDistance += linearDistance; feedTime += seconds; }
                rotary += rotaryDistance;
                elapsed += seconds;

                var steps = Math.Max(1, Math.Max(
                    (int)Math.Ceiling(linearDistance / options.MaximumInterpolationStep),
                    (int)Math.Ceiling(rotaryDistance / options.MaximumRotaryInterpolationDegrees)));
                CheckSweptSegment(previous.Position, current.Position, radius, fluteLength,
                    options, originX, originY, originZ, stockLength, stockWidth, stockHeight,
                    current.Kind, findings, path.OperationId, i, current.ArcCenter, current.ArcClockwise);
                var feedBefore = feedDistance - (isRapid ? 0 : linearDistance);
                var rapidBefore = rapidDistance - (isRapid ? linearDistance : 0);
                for (var step = 1; step <= steps; step++)
                {
                    var t = (double)step / steps;
                    var position = Interpolate(previous.Position, current.Position, t, current.ArcCenter, current.ArcClockwise);
                    frames.Add(new SimulationFrame(i, step, steps, position,
                        elapsed - seconds + seconds * t,
                        feedBefore + (isRapid ? 0 : linearDistance * t),
                        rapidBefore + (isRapid ? linearDistance * t : 0), path.OperationId));
                }
            }
        }

        if (findings.Count == 0)
            findings.Add(new(SimulationSeverity.Pass, "GEOMETRY_PASS", "No configured stock, travel, flute or holder checks reported a violation."));
        return Result();

        ToolpathSimulationResult Result() => new(frames, new ToolpathVerificationReport(findings),
            feedDistance, rapidDistance, feedTime, rapidTime, feedTime + rapidTime, rotary,
            ToolpathFingerprint.Compute(toolpaths), ProjectFingerprint.Compute(project));
    }

    private static void CheckLimitConfiguration(ToolpathSimulationOptions options, List<SimulationFinding> findings, bool hasRotaryMoves)
    {
        foreach (var item in new[] { ("X", options.XLimits), ("Y", options.YLimits), ("Z", options.ZLimits) })
        {
            if (item.Item2 is null)
                findings.Add(new(SimulationSeverity.Warning, "MACHINE_LIMITS_NOT_CONFIGURED", $"Machine {item.Item1} travel limits are not configured; only stock limits can be checked."));
            else if (!item.Item2.IsConfigured)
                findings.Add(new(SimulationSeverity.Error, "INVALID_MACHINE_LIMITS", $"Machine {item.Item1} travel limits are incomplete or invalid."));
        }
        if (hasRotaryMoves)
        {
            if (options.ALimits is null)
                findings.Add(new(SimulationSeverity.Warning, "A_LIMITS_NOT_CONFIGURED", "A-axis travel limits are not configured; indexed A values cannot be certified against machine travel."));
            else if (!options.ALimits.IsConfigured)
                findings.Add(new(SimulationSeverity.Error, "INVALID_MACHINE_LIMITS", "Machine A-axis travel limits are incomplete or invalid."));
        }
    }

    private static void CheckPointLimits(ToolpathPosition p, ToolpathSimulationOptions o,
        List<SimulationFinding> findings, Guid operationId, int segment)
    {
        CheckAxis("X", p.X, o.XLimits, findings, operationId, segment);
        CheckAxis("Y", p.Y, o.YLimits, findings, operationId, segment);
        CheckAxis("Z", p.Z, o.ZLimits, findings, operationId, segment);
        if (p.A is double a) CheckAxis("A", a, o.ALimits, findings, operationId, segment);
    }

    private static void CheckAxis(string name, double value, SimulationAxisLimits? limits,
        List<SimulationFinding> findings, Guid operationId, int segment)
    {
        if (limits?.IsConfigured == true && !limits.Contains(value))
            findings.Add(new(SimulationSeverity.Error, "MACHINE_TRAVEL_LIMIT", $"{name}-axis coordinate exceeds configured machine travel.", operationId, segment));
    }

    private static void CheckToolEnvelope(ToolpathPosition p, double radius, double fluteLength,
        ToolpathSimulationOptions options, double ox, double oy, double oz, double length,
        double width, double height, ToolpathMoveKind kind, List<SimulationFinding> findings,
        Guid operationId, int segment)
    {
        var minX = ox; var maxX = ox + length; var minY = oy; var maxY = oy + width;
        var cutterOverlapsStockZ = p.Z <= oz + Epsilon && p.Z >= oz - height - Epsilon;
        if (cutterOverlapsStockZ && (p.X - radius < minX - Epsilon || p.X + radius > maxX + Epsilon ||
            p.Y - radius < minY - Epsilon || p.Y + radius > maxY + Epsilon))
            findings.Add(new(SimulationSeverity.Error, "CUTTER_OUTSIDE_STOCK", "Swept cutter radius crosses the stock XY boundary while vertically overlapping stock.", operationId, segment));
        var depth = oz - p.Z;
        if (kind is ToolpathMoveKind.Cutting or ToolpathMoveKind.LeadIn or ToolpathMoveKind.LeadOut)
        {
            if (depth > fluteLength + Epsilon)
                findings.Add(new(SimulationSeverity.Error, "FLUTE_LENGTH_EXCEEDED", "Cut depth exceeds the configured cutting/flute length.", operationId, segment));
            if (depth > height + Epsilon)
                findings.Add(new(SimulationSeverity.Error, "STOCK_DEPTH_EXCEEDED", "Tool tip penetrates below the stock bottom.", operationId, segment));
        }
        if (options.HolderDiameter is double holderDiameter && options.HolderLength is double holderLength)
        {
            var holderBottom = p.Z + (options.ToolStickout ?? fluteLength);
            var holderTop = holderBottom + holderLength;
            var holderOverlapsStockZ = holderBottom < oz - Epsilon && holderTop > oz - height + Epsilon;
            var holderOverlapsXY = p.X + holderDiameter / 2 > minX && p.X - holderDiameter / 2 < maxX &&
                p.Y + holderDiameter / 2 > minY && p.Y - holderDiameter / 2 < maxY;
            if (holderOverlapsStockZ && holderOverlapsXY)
                findings.Add(new(SimulationSeverity.Error, "HOLDER_COLLISION", "Holder/collet swept envelope intersects the stock volume.", operationId, segment));
        }
        if (kind == ToolpathMoveKind.Rapid)
        {
            var overlapsXY = p.X + radius > minX && p.X - radius < maxX &&
                p.Y + radius > minY && p.Y - radius < maxY;
            if (overlapsXY && p.Z < oz - Epsilon && p.Z > oz - height - Epsilon)
                findings.Add(new(SimulationSeverity.Error, "RAPID_THROUGH_STOCK", "Rapid/retract move enters the stock volume.", operationId, segment));
        }
    }

    private static void CheckSweptSegment(ToolpathPosition from, ToolpathPosition to, double radius,
        double fluteLength, ToolpathSimulationOptions options, double ox, double oy, double oz,
        double length, double width, double height, ToolpathMoveKind kind,
        List<SimulationFinding> findings, Guid operationId, int segment,
        ToolpathPosition? arcCenter, bool arcClockwise)
    {
        var pathMinX = Math.Min(from.X, to.X);
        var pathMaxX = Math.Max(from.X, to.X);
        var pathMinY = Math.Min(from.Y, to.Y);
        var pathMaxY = Math.Max(from.Y, to.Y);
        if (arcCenter is not null)
        {
            if (kind == ToolpathMoveKind.Rapid || !double.IsFinite(arcCenter.X) || !double.IsFinite(arcCenter.Y))
                findings.Add(new(SimulationSeverity.Error, "ARC_METADATA_INVALID", "Arc metadata requires a finite center and a cutting/lead move.", operationId, segment));
            else
            {
                var startRadius = Math.Sqrt(Math.Pow(from.X - arcCenter.X, 2) + Math.Pow(from.Y - arcCenter.Y, 2));
                var endRadius = Math.Sqrt(Math.Pow(to.X - arcCenter.X, 2) + Math.Pow(to.Y - arcCenter.Y, 2));
                if (!double.IsFinite(startRadius) || startRadius <= Epsilon ||
                    Math.Abs(startRadius - endRadius) > Math.Max(0.01, startRadius * 0.001))
                    findings.Add(new(SimulationSeverity.Error, "ARC_RADIUS_MISMATCH", "Arc start/end radii do not match the explicit I/J center.", operationId, segment));
                else
                {
                    var bounds = GetArcBounds(from, to, arcCenter, arcClockwise);
                    pathMinX = bounds.MinX;
                    pathMaxX = bounds.MaxX;
                    pathMinY = bounds.MinY;
                    pathMaxY = bounds.MaxY;
                    CheckAxis("X", pathMinX, options.XLimits, findings, operationId, segment);
                    CheckAxis("X", pathMaxX, options.XLimits, findings, operationId, segment);
                    CheckAxis("Y", pathMinY, options.YLimits, findings, operationId, segment);
                    CheckAxis("Y", pathMaxY, options.YLimits, findings, operationId, segment);
                }
            }
        }

        // Include all cardinal extrema on the commanded sweep, not just its chord.
        var minX = pathMinX - radius;
        var maxX = pathMaxX + radius;
        var minY = pathMinY - radius;
        var maxY = pathMaxY + radius;
        var overlapsStockZ = Math.Min(from.Z, to.Z) <= oz + Epsilon &&
            Math.Max(from.Z, to.Z) >= oz - height - Epsilon;
        var overlapsStockXY = maxX > ox && minX < ox + length && maxY > oy && minY < oy + width;
        if (overlapsStockZ && (minX < ox - Epsilon || maxX > ox + length + Epsilon ||
            minY < oy - Epsilon || maxY > oy + width + Epsilon))
            findings.Add(new(SimulationSeverity.Error,
                arcCenter is null ? "SWEPT_CUTTER_OUTSIDE_STOCK" : "ARC_SWEEP_OUTSIDE_STOCK",
                "Interpolated cutter swept volume crosses the stock XY boundary.", operationId, segment));

        if (kind == ToolpathMoveKind.Rapid && overlapsStockZ && overlapsStockXY)
            findings.Add(new(SimulationSeverity.Error, "RAPID_THROUGH_STOCK", "Rapid segment swept volume intersects the stock.", operationId, segment));

        if (kind is ToolpathMoveKind.Cutting or ToolpathMoveKind.LeadIn or ToolpathMoveKind.LeadOut)
        {
            var maximumDepth = oz - Math.Min(from.Z, to.Z);
            if (maximumDepth > fluteLength + Epsilon)
                findings.Add(new(SimulationSeverity.Error, "FLUTE_LENGTH_EXCEEDED", "Interpolated cutting segment exceeds the configured flute length.", operationId, segment));
            if (maximumDepth > height + Epsilon)
                findings.Add(new(SimulationSeverity.Error, "STOCK_DEPTH_EXCEEDED", "Interpolated cutting segment penetrates below the stock bottom.", operationId, segment));
        }

        if (options.HolderDiameter is double holderDiameter && options.HolderLength is double holderLength &&
            options.ToolStickout is double stickout)
        {
            var holderRadius = holderDiameter / 2;
            var holderMinX = pathMinX - holderRadius;
            var holderMaxX = pathMaxX + holderRadius;
            var holderMinY = pathMinY - holderRadius;
            var holderMaxY = pathMaxY + holderRadius;
            var holderBottomMin = Math.Min(from.Z, to.Z) + stickout;
            var holderTopMax = Math.Max(from.Z, to.Z) + stickout + holderLength;
            var holderOverlapsStockZ = holderBottomMin < oz - Epsilon && holderTopMax > oz - height + Epsilon;
            var holderOverlapsStockXY = holderMaxX > ox && holderMinX < ox + length &&
                holderMaxY > oy && holderMinY < oy + width;
            if (holderOverlapsStockZ && holderOverlapsStockXY)
                findings.Add(new(SimulationSeverity.Error, "HOLDER_COLLISION", "Swept holder/collet envelope intersects the stock volume.", operationId, segment));
        }

        var pathLength = arcCenter is null
            ? Math.Sqrt(Math.Pow(to.X-from.X,2) + Math.Pow(to.Y-from.Y,2) + Math.Pow(to.Z-from.Z,2))
            : Math.Sqrt(Math.Pow(ArcLength(from, to, arcCenter, arcClockwise), 2) + Math.Pow(to.Z-from.Z,2));
        var samples = Math.Max(1, (int)Math.Ceiling(pathLength / options.MaximumInterpolationStep));
        for (var i = 0; i <= samples; i++)
        {
            var p = Interpolate(from, to, (double)i / samples, arcCenter, arcClockwise);
            CheckToolEnvelope(p, radius, fluteLength, options, ox, oy, oz, length, width, height,
                kind, findings, operationId, segment);
        }
    }

    private static (double MinX, double MaxX, double MinY, double MaxY) GetArcBounds(
        ToolpathPosition from, ToolpathPosition to, ToolpathPosition center, bool clockwise)
    {
        var start = Math.Atan2(from.Y - center.Y, from.X - center.X);
        var end = Math.Atan2(to.Y - center.Y, to.X - center.X);
        var sweep = ArcSweep(start, end, clockwise);
        var radius = Math.Sqrt(Math.Pow(from.X - center.X, 2) + Math.Pow(from.Y - center.Y, 2));
        var points = new List<(double X, double Y)> { (from.X, from.Y), (to.X, to.Y) };
        foreach (var angle in new[] { 0d, Math.PI / 2, Math.PI, Math.PI * 1.5 })
        {
            var within = sweep >= 0
                ? NormalizeRadians(angle - start) <= sweep + Epsilon
                : NormalizeRadians(start - angle) <= -sweep + Epsilon;
            if (within) points.Add((center.X + radius * Math.Cos(angle), center.Y + radius * Math.Sin(angle)));
        }
        return (points.Min(p => p.X), points.Max(p => p.X), points.Min(p => p.Y), points.Max(p => p.Y));
    }

    private static double ArcLength(ToolpathPosition from, ToolpathPosition to,
        ToolpathPosition center, bool clockwise)
    {
        var radius = Math.Sqrt(Math.Pow(from.X - center.X, 2) + Math.Pow(from.Y - center.Y, 2));
        var start = Math.Atan2(from.Y - center.Y, from.X - center.X);
        var end = Math.Atan2(to.Y - center.Y, to.X - center.X);
        return radius * Math.Abs(ArcSweep(start, end, clockwise));
    }

    private static double ArcSweep(double start, double end, bool clockwise)
    {
        var ccw = NormalizeRadians(end - start);
        if (ccw <= Epsilon) return clockwise ? -2 * Math.PI : 2 * Math.PI;
        return clockwise ? ccw - 2 * Math.PI : ccw;
    }

    private static double NormalizeRadians(double angle)
    {
        var full = 2 * Math.PI;
        var value = angle % full;
        return value < 0 ? value + full : value;
    }

    private static ToolpathPosition Interpolate(ToolpathPosition from, ToolpathPosition to, double t,
        ToolpathPosition? arcCenter, bool clockwise)
    {
        if (arcCenter is null) return Lerp(from, to, t);
        var radius = Math.Sqrt(Math.Pow(from.X - arcCenter.X, 2) + Math.Pow(from.Y - arcCenter.Y, 2));
        var start = Math.Atan2(from.Y - arcCenter.Y, from.X - arcCenter.X);
        var end = Math.Atan2(to.Y - arcCenter.Y, to.X - arcCenter.X);
        var angle = start + ArcSweep(start, end, clockwise) * t;
        return new ToolpathPosition(arcCenter.X + radius * Math.Cos(angle),
            arcCenter.Y + radius * Math.Sin(angle),
            from.Z + (to.Z - from.Z) * t,
            from.A.HasValue && to.A.HasValue ? from.A.Value + (to.A.Value - from.A.Value) * t : null);
    }

    private static ToolpathPosition Lerp(ToolpathPosition a, ToolpathPosition b, double t) =>
        new(a.X + (b.X-a.X)*t, a.Y + (b.Y-a.Y)*t, a.Z + (b.Z-a.Z)*t,
            a.A.HasValue && b.A.HasValue ? a.A.Value + (b.A.Value-a.A.Value)*t : null);

    private static bool Finite(ToolpathPosition p) => double.IsFinite(p.X) &&
        double.IsFinite(p.Y) && double.IsFinite(p.Z) && (!p.A.HasValue || double.IsFinite(p.A.Value));
    private static bool IsValidOptionalPositive(double? x) => !x.HasValue || (double.IsFinite(x.Value) && x.Value > 0);
    private static bool IsValidOptionalNonNegative(double? x) => !x.HasValue || (double.IsFinite(x.Value) && x.Value >= 0);
}


/// <summary>Stable identity for the exact ordered toolpath set that Phase 11 verified.</summary>
public static class ToolpathFingerprint
{
    public static string Compute(IReadOnlyList<GeneratedOperationToolpath>? toolpaths)
    {
        if (toolpaths is null) return string.Empty;
        var payload = System.Text.Json.JsonSerializer.Serialize(toolpaths);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(payload)));
    }
}

/// <summary>Stable identity for the project configuration that Phase 11 verified.</summary>
public static class ProjectFingerprint
{
    public static string Compute(ProjectDocument? project)
    {
        if (project is null) return string.Empty;
        var payload = System.Text.Json.JsonSerializer.Serialize(project);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(payload)));
    }
}
