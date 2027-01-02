namespace JandaliCnc4Axis.Core.Cam;

/// <summary>Limits for deterministic conversion of generated CAM moves into canonical motion blocks.</summary>
public sealed record CamExecutionAdapterOptions
{
    public double RapidRateMmPerMinute { get; init; } = 3000;
    /// <summary>Units used by generated CAM positions and linear feeds; machine start position is always mm.</summary>
    public string InputUnits { get; init; } = "mm";
    public double ArcChordToleranceMm { get; init; } = 0.02;
    public int MaximumSegmentsPerArc { get; init; } = 10_000;
    public int MaximumCanonicalMoves { get; init; } = 250_000;
    public double ArcRadiusToleranceMm { get; init; } = 1e-5;
}

/// <summary>Provenance for one canonical segment emitted from an original CAM move.</summary>
public sealed record CamExecutionSource(
    int SourceLine,
    Guid OperationId,
    string OperationName,
    int OriginalMoveIndex,
    int SegmentIndex,
    int SegmentCount,
    ToolpathMoveKind OriginalKind);

/// <summary>
/// A canonical planner input plus stable CAM operation/move provenance.
/// SourceLine groups all tessellated chords from one original CAM move for Single Block.
/// </summary>
public sealed record CamExecutionProgram(
    ExternalGCodeProgram Program,
    IReadOnlyList<CamExecutionSource> Sources,
    string ToolpathFingerprint,
    ToolpathPosition InitialPosition);

/// <summary>
/// Converts validated generated CAM coordinates directly to the canonical motion model.
/// It does not emit text G-code, parse text, connect to hardware, or infer the initial position.
/// </summary>
public static class CamExecutionAdapter
{
    private const double Epsilon = 1e-9;

    public static CamExecutionProgramResult Convert(
        IReadOnlyList<GeneratedOperationToolpath>? toolpaths,
        ToolpathPosition? initialPosition,
        CamExecutionAdapterOptions? options = null)
    {
        options ??= new CamExecutionAdapterOptions();
        var errors = new List<string>();
        var moves = new List<ExternalGCodeMove>();
        var lines = new List<ExternalGCodeLine>();
        var sources = new List<CamExecutionSource>();

        if (toolpaths is null || toolpaths.Count == 0)
            return Fail("At least one generated CAM operation toolpath is required.");
        if (initialPosition is null || !Finite(initialPosition))
            return Fail("An explicit finite current machine position is required; the adapter will not assume a start position.");
        var inputUnits = options.InputUnits?.Trim();
        var scaleToMm = string.Equals(inputUnits, "inch", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(inputUnits, "in", StringComparison.OrdinalIgnoreCase) ? 25.4 :
            string.Equals(inputUnits, "mm", StringComparison.OrdinalIgnoreCase) ? 1d : double.NaN;
        if (!double.IsFinite(scaleToMm) ||
            !double.IsFinite(options.RapidRateMmPerMinute) || options.RapidRateMmPerMinute <= 0 ||
            !double.IsFinite(options.ArcChordToleranceMm) || options.ArcChordToleranceMm <= 0 ||
            !double.IsFinite(options.ArcRadiusToleranceMm) || options.ArcRadiusToleranceMm < 0 ||
            options.MaximumSegmentsPerArc is < 1 or > 100_000 ||
            options.MaximumCanonicalMoves is < 1 or > 250_000)
            return Fail("Adapter rates, tolerances and segment caps must be finite and within supported bounds.");

        var current = initialPosition;
        var sourceLine = 0;
        var total = 0;

        foreach (var path in toolpaths)
        {
            if (path is null || path.OperationId == Guid.Empty || string.IsNullOrWhiteSpace(path.OperationName) ||
                path.Moves is null || path.Moves.Count == 0)
                return Fail("Every CAM operation must have an identity, name and at least one move.");

            for (var moveIndex = 0; moveIndex < path.Moves.Count; moveIndex++)
            {
                var move = path.Moves[moveIndex];
                sourceLine++;
                if (move is null || !Finite(move.Position) || !FiniteOptional(move.ArcCenter) ||
                    !double.IsFinite(move.FeedRate) || move.FeedRate <= 0 || !Enum.IsDefined(move.Kind))
                    return Fail($"Operation '{path.OperationName}', move {moveIndex}: invalid position, feed, kind or arc metadata.");
                var targetPosition = ScalePosition(move.Position, scaleToMm);
                var arcCenter = move.ArcCenter is null ? null : ScalePosition(move.ArcCenter, scaleToMm);
                var feedRateMmPerMinute = move.FeedRate * scaleToMm;
                if (!Finite(targetPosition) || !FiniteOptional(arcCenter) || !double.IsFinite(feedRateMmPerMinute))
                    return Fail($"Operation '{path.OperationName}', move {moveIndex}: unit conversion overflowed.");

                var kind = move.Kind switch
                {
                    ToolpathMoveKind.Rapid => ToolpathMoveKind.Rapid,
                    ToolpathMoveKind.Retract => ToolpathMoveKind.Retract,
                    _ => ToolpathMoveKind.Cutting
                };
                var rate = kind == ToolpathMoveKind.Rapid ? options.RapidRateMmPerMinute : feedRateMmPerMinute;
                if (!double.IsFinite(rate) || rate <= 0)
                    return Fail($"Operation '{path.OperationName}', move {moveIndex}: motion feed is invalid.");

                IReadOnlyList<ToolpathPosition> targets;
                if (arcCenter is null)
                {
                    targets = new[] { targetPosition };
                }
                else
                {
                    var arc = TessellateArc(current, targetPosition, arcCenter,
                        move.ArcClockwise, options);
                    if (!arc.Success)
                        return Fail($"Operation '{path.OperationName}', move {moveIndex}: {arc.Error}");
                    targets = arc.Points;
                }

                if (total + targets.Count > options.MaximumCanonicalMoves)
                    return Fail($"Canonical CAM program exceeds the {options.MaximumCanonicalMoves} move cap.");

                var firstIndex = moves.Count;
                var segmentCount = targets.Count;
                var segmentIndex = 0;
                foreach (var target in targets)
                {
                    if (!Finite(target))
                        return Fail($"Operation '{path.OperationName}', move {moveIndex}: tessellation produced a non-finite point.");
                    if (Math.Abs(target.X - current.X) <= Epsilon &&
                        Math.Abs(target.Y - current.Y) <= Epsilon &&
                        Math.Abs(target.Z - current.Z) <= Epsilon &&
                        Math.Abs((target.A ?? current.A ?? 0) - (current.A ?? 0)) <= Epsilon)
                    {
                        current = target;
                        segmentIndex++;
                        continue;
                    }
                    moves.Add(new ExternalGCodeMove(sourceLine, kind, current, target,
                        rate, null, false, kind == ToolpathMoveKind.Rapid ? 0 : 1));
                    sources.Add(new CamExecutionSource(sourceLine, path.OperationId, path.OperationName,
                        moveIndex, segmentIndex, segmentCount, move.Kind));
                    current = target;
                    segmentIndex++;
                }

                if (moves.Count == firstIndex)
                    return Fail($"Operation '{path.OperationName}', move {moveIndex}: zero-length move cannot be executed.");
                lines.Add(new ExternalGCodeLine(sourceLine,
                    $"CAM {path.OperationName} / {move.Kind} / move {moveIndex + 1}",
                    firstIndex, null, true));
                total += targets.Count;
            }
        }

        if (moves.Count == 0) return Fail("CAM conversion produced no executable canonical motion.");
        var fingerprint = ToolpathFingerprint.Compute(toolpaths);
        var program = new ExternalGCodeProgram("Generated CAM operations", lines, moves,
            Array.Empty<ExternalGCodeIssue>(), Array.Empty<string>(), false);
        return new CamExecutionProgramResult(new CamExecutionProgram(program, sources, fingerprint, initialPosition), errors);

        CamExecutionProgramResult Fail(string message)
        {
            errors.Add(message);
            return new CamExecutionProgramResult(null, errors);
        }
    }

    private static (bool Success, IReadOnlyList<ToolpathPosition> Points, string? Error) TessellateArc(
        ToolpathPosition start, ToolpathPosition end, ToolpathPosition center,
        bool clockwise, CamExecutionAdapterOptions options)
    {
        if (Math.Abs(start.Z - end.Z) > Epsilon ||
            Math.Abs((start.A ?? 0) - (end.A ?? 0)) > Epsilon)
            return (false, Array.Empty<ToolpathPosition>(), "Only planar XY arcs with constant Z and A are supported.");
        if (center.A.HasValue != start.A.HasValue ||
            (center.A.HasValue && Math.Abs(center.A.Value - start.A!.Value) > Epsilon))
            return (false, Array.Empty<ToolpathPosition>(), "Arc center A metadata must match the explicit rotary position.");
        if (Math.Abs(start.Z - center.Z) > options.ArcRadiusToleranceMm)
            return (false, Array.Empty<ToolpathPosition>(), "Arc center Z must match the arc plane.");

        var r0 = Distance2D(start, center);
        var r1 = Distance2D(end, center);
        if (!double.IsFinite(r0) || !double.IsFinite(r1) || r0 <= Epsilon ||
            Math.Abs(r0 - r1) > options.ArcRadiusToleranceMm)
            return (false, Array.Empty<ToolpathPosition>(), "Arc radii are zero, non-finite or inconsistent.");

        var a0 = Math.Atan2(start.Y - center.Y, start.X - center.X);
        var a1 = Math.Atan2(end.Y - center.Y, end.X - center.X);
        var sweep = Sweep(a0, a1, clockwise);
        var tolerance = Math.Min(options.ArcChordToleranceMm, r0);
        var maxAngle = tolerance >= r0 ? Math.PI :
            2 * Math.Acos(Math.Clamp(1 - tolerance / r0, -1, 1));
        if (!double.IsFinite(maxAngle) || maxAngle <= Epsilon)
            return (false, Array.Empty<ToolpathPosition>(), "Arc chord tolerance cannot produce a stable segment angle.");
        var countDouble = Math.Ceiling(Math.Abs(sweep) / maxAngle);
        if (!double.IsFinite(countDouble) || countDouble < 1 || countDouble > options.MaximumSegmentsPerArc)
            return (false, Array.Empty<ToolpathPosition>(), "Arc tessellation exceeds the configured per-arc segment cap.");

        var count = (int)countDouble;
        var points = new ToolpathPosition[count];
        for (var i = 1; i <= count; i++)
        {
            if (i == count) { points[i - 1] = end; continue; }
            var angle = a0 + sweep * i / count;
            points[i - 1] = new ToolpathPosition(
                center.X + r0 * Math.Cos(angle),
                center.Y + r0 * Math.Sin(angle),
                start.Z,
                start.A);
        }
        return (true, points, null);
    }

    private static double Sweep(double start, double end, bool clockwise)
    {
        var full = 2 * Math.PI;
        var ccw = (end - start) % full;
        if (ccw < 0) ccw += full;
        if (ccw <= Epsilon) return clockwise ? -full : full;
        return clockwise ? ccw - full : ccw;
    }

    private static ToolpathPosition ScalePosition(ToolpathPosition value, double scale) =>
        new(value.X * scale, value.Y * scale, value.Z * scale, value.A);

    private static double Distance2D(ToolpathPosition a, ToolpathPosition b) =>
        Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

    private static bool Finite(ToolpathPosition value) =>
        double.IsFinite(value.X) && double.IsFinite(value.Y) && double.IsFinite(value.Z) &&
        (!value.A.HasValue || double.IsFinite(value.A.Value));

    private static bool FiniteOptional(ToolpathPosition? value) => value is null || Finite(value);
}

public sealed record CamExecutionProgramResult(CamExecutionProgram? ExecutionProgram,
    IReadOnlyList<string> Errors)
{
    public bool IsValid => ExecutionProgram is not null && Errors.Count == 0;
}
