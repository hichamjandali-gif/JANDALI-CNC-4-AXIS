namespace JandaliCnc4Axis.Core.Cam;

public enum MotionAxis { X, Y, Z, A }
public enum MotionCurveType { Trapezoidal, SCurve }
public enum MotionPathControlMode { ExactStop = 61, Continuous = 64 }

public sealed record AxisKinematicLimits(double MaximumVelocity, double MaximumAcceleration,
    double MaximumJerk, double? Minimum = null, double? Maximum = null);

public sealed record MotionPlannerOptions
{
    public IReadOnlyDictionary<MotionAxis, AxisKinematicLimits> AxisLimits { get; init; } =
        new Dictionary<MotionAxis, AxisKinematicLimits>();
    public bool FourAxisEnabled { get; init; }
    public bool AAxisEnabled { get; init; }
    public double? RotaryRadiusMm { get; init; }
    public MotionCurveType CurveType { get; init; } = MotionCurveType.Trapezoidal;
    public double JunctionDeviationMm { get; init; } = 0.02;
    public double SamplePeriodSeconds { get; init; } = 0.01;
    public bool SingleBlock { get; init; }
    public bool OptionalStopEnabled { get; init; }
    public IReadOnlySet<int> MandatoryStopSourceLines { get; init; } = new HashSet<int>();
    public IReadOnlyDictionary<int, MotionPathControlMode> PathControlBySourceLine { get; init; } =
        new Dictionary<int, MotionPathControlMode>();
}

public sealed record MotionPlannerIssue(int? SourceLine, string Code, string Message);
public sealed record MotionPlanSample(double TimeSeconds, double PathDistanceMm,
    double VelocityMmPerSecond, double AccelerationMmPerSecondSquared,
    ToolpathPosition Position, int SourceLine, string PathUnit = "mm",
    string VelocityUnit = "mm/s", string AccelerationUnit = "mm/s²");
public sealed record PlannedMotionBlock(int SourceLine, int CanonicalMoveIndex,
    ToolpathPosition Start, ToolpathPosition End, double PathLengthMm,
    double DurationSeconds, double EntryVelocity, double ExitVelocity,
    IReadOnlyList<MotionPlanSample> Samples, string PathUnit = "mm", string VelocityUnit = "mm/s");
public sealed record MotionPlan(IReadOnlyList<PlannedMotionBlock> Blocks,
    IReadOnlyList<MotionPlannerIssue> Issues, double TotalDurationSeconds)
{
    public bool IsValid => Issues.Count == 0 && (Blocks.Count > 0 || TotalDurationSeconds == 0);
}

/// <summary>Deterministic offline path planner. All rotary conversion is explicit and dimensionally checked.</summary>
public static class MotionPlanner
{
    private const double Epsilon = 1e-9;
    private const int MaximumSamplesPerMove = 250_000;
    private const int MaximumSamplesPerPlan = 2_000_000;
    private sealed record Geometry(double Length, double[] Direction, double Vmax, double Amax, double Jmax, bool RotaryOnly = false);
    private sealed record Phase(double Duration, double Jerk);
    private sealed record Profile(double Duration, IReadOnlyList<(double T, double S, double V, double A)> Samples);

    public static MotionPlan Plan(UnifiedGCodeResult result, MotionPlannerOptions? options)
    {
        if (result is null || options is null) return Plan(result?.Program, options, result?.ModalStates);
        var modal = result.ModalStates.Where(x => x.SourceLine > 0)
            .GroupBy(x => x.SourceLine).ToDictionary(x => x.Key, x => x.Last().PathControlMode == 61
                ? MotionPathControlMode.ExactStop : MotionPathControlMode.Continuous);
        return Plan(result.Program, options with { PathControlBySourceLine = modal }, result.ModalStates);
    }

    public static MotionPlan Plan(ExternalGCodeProgram? program, MotionPlannerOptions? options) =>
        Plan(program, options, null);

    public static MotionPlan Plan(ExternalGCodeProgram? program, MotionPlannerOptions? options,
        IReadOnlyList<GCodeModalSnapshot>? modalStates)
    {
        var issues = new List<MotionPlannerIssue>();
        if (program is null || !program.IsValid)
            return Invalid("PROGRAM_INVALID", "A valid interpreted program is required.");
        if (options is null || !double.IsFinite(options.SamplePeriodSeconds) ||
            options.SamplePeriodSeconds <= 0 || options.SamplePeriodSeconds > 1 ||
            !double.IsFinite(options.JunctionDeviationMm) || options.JunctionDeviationMm <= 0 ||
            !Enum.IsDefined(options.CurveType))
            return Invalid("OPTIONS_INVALID", "Curve, junction deviation and sample period must be valid and finite.");

        var geometries = new List<Geometry>();
        foreach (var move in program.Moves)
        {
            var g = BuildGeometry(move, options, issues);
            if (g is not null) geometries.Add(g);
        }
        if (issues.Count > 0 || geometries.Count != program.Moves.Count)
            return new MotionPlan(Array.Empty<PlannedMotionBlock>(), issues, 0);

        var count = program.Moves.Count;
        var junction = new double[Math.Max(0, count - 1)];
        for (var i = 0; i < junction.Length; i++)
        {
            var current = program.Moves[i];
            var next = program.Moves[i + 1];
            var sourceBlockBoundary = current.SourceLine != next.SourceLine;
            var exactStop = sourceBlockBoundary &&
                (options.SingleBlock ||
                 options.PathControlBySourceLine.GetValueOrDefault(current.SourceLine, MotionPathControlMode.Continuous) == MotionPathControlMode.ExactStop ||
                 options.PathControlBySourceLine.GetValueOrDefault(next.SourceLine, MotionPathControlMode.Continuous) == MotionPathControlMode.ExactStop ||
                 HasMandatoryStopBetween(program, current.SourceLine, next.SourceLine, options));
            junction[i] = exactStop ? 0 : JunctionSpeed(geometries[i], geometries[i + 1], options.JunctionDeviationMm);
        }

        var entry = new double[count];
        var exit = new double[count];
        for (var i = 0; i < count; i++)
        {
            entry[i] = i == 0 ? 0 : junction[i - 1];
            exit[i] = i == count - 1 ? 0 : junction[i];
        }
        // Forward and backward reachability passes prevent a junction request exceeding either block's acceleration envelope.
        for (var i = 0; i < count; i++)
        {
            var reachable = Math.Sqrt(entry[i] * entry[i] + 2 * geometries[i].Amax * geometries[i].Length);
            exit[i] = Math.Min(exit[i], Math.Min(reachable, geometries[i].Vmax));
            if (i + 1 < count) entry[i + 1] = Math.Min(entry[i + 1], exit[i]);
        }
        for (var i = count - 1; i >= 0; i--)
        {
            var reachable = Math.Sqrt(exit[i] * exit[i] + 2 * geometries[i].Amax * geometries[i].Length);
            entry[i] = Math.Min(entry[i], Math.Min(reachable, geometries[i].Vmax));
            if (i > 0) exit[i - 1] = Math.Min(exit[i - 1], entry[i]);
        }

        var blocks = new List<PlannedMotionBlock>(count);
        long totalSamples = 0;
        double elapsed = 0;
        for (var i = 0; i < count; i++)
        {
            var move = program.Moves[i];
            var geometry = geometries[i];
            var profile = options.CurveType == MotionCurveType.Trapezoidal
                ? BuildTrapezoid(geometry.Length, entry[i], exit[i], geometry.Vmax, geometry.Amax, options.SamplePeriodSeconds)
                : BuildSCurve(geometry.Length, entry[i], exit[i], geometry.Vmax, geometry.Amax, geometry.Jmax, options.SamplePeriodSeconds);
            if (profile is null)
            {
                issues.Add(new(move.SourceLine, "PROFILE_INFEASIBLE",
                    $"The selected {options.CurveType} profile cannot satisfy the move length, entry/exit speeds, axis limits or sample safety cap."));
                continue;
            }
            totalSamples += profile.Samples.Count;
            if (totalSamples > MaximumSamplesPerPlan)
            {
                issues.Add(new(move.SourceLine, "PLAN_SAMPLE_LIMIT",
                    $"The motion plan exceeds the {MaximumSamplesPerPlan} sample safety cap."));
                break;
            }

            var samples = profile.Samples.Select(sample =>
            {
                var ratio = geometry.Length <= Epsilon ? 1d : Math.Clamp(sample.S / geometry.Length, 0, 1);
                var aStart = move.Start.A ?? 0;
                var aEnd = move.End.A ?? aStart;
                double? aPosition = move.Start.A.HasValue || move.End.A.HasValue
                    ? aStart + (aEnd - aStart) * ratio : null;
                var position = new ToolpathPosition(
                    move.Start.X + (move.End.X - move.Start.X) * ratio,
                    move.Start.Y + (move.End.Y - move.Start.Y) * ratio,
                    move.Start.Z + (move.End.Z - move.Start.Z) * ratio,
                    aPosition);
                var pathUnit = geometry.RotaryOnly ? "deg" : "mm";
                var velocityUnit = geometry.RotaryOnly ? "deg/s" : "mm/s";
                var accelerationUnit = geometry.RotaryOnly ? "deg/s²" : "mm/s²";
                return new MotionPlanSample(elapsed + sample.T, sample.S, sample.V, sample.A, position,
                    move.SourceLine, pathUnit, velocityUnit, accelerationUnit);
            }).ToArray();
            blocks.Add(new(move.SourceLine, i, move.Start, move.End, geometry.Length,
                profile.Duration, entry[i], exit[i], samples, geometry.RotaryOnly ? "deg" : "mm",
                geometry.RotaryOnly ? "deg/s" : "mm/s"));
            elapsed += profile.Duration;
        }
        return new MotionPlan(blocks, issues, elapsed);

        MotionPlan Invalid(string code, string message) =>
            new(Array.Empty<PlannedMotionBlock>(), new[] { new MotionPlannerIssue(null, code, message) }, 0);
    }

    /// <summary>
    /// Builds a simulation-only feed-hold tail from the current point to the active segment end,
    /// ending at zero velocity. It fails closed when the remaining segment is too short to stop.
    /// </summary>
    public static MotionPlan CreateFeedHoldDeceleration(ToolpathPosition current, ToolpathPosition segmentEnd,
        int sourceLine, double currentVelocity, MotionPlannerOptions options)
    {
        if (options is null || !double.IsFinite(currentVelocity) || currentVelocity < 0)
            return new MotionPlan(Array.Empty<PlannedMotionBlock>(),
                new[] { new MotionPlannerIssue(sourceLine, "FEED_HOLD_OPTIONS_INVALID", "Feed-hold state is invalid.") }, 0);
        if (currentVelocity <= Epsilon)
            return new MotionPlan(Array.Empty<PlannedMotionBlock>(), Array.Empty<MotionPlannerIssue>(), 0);
        var move = new ExternalGCodeMove(sourceLine, ToolpathMoveKind.Rapid, current, segmentEnd, 0, null, false, 0);
        var issues = new List<MotionPlannerIssue>();
        var geometry = BuildGeometry(move, options, issues);
        if (geometry is null || issues.Count > 0)
            return new MotionPlan(Array.Empty<PlannedMotionBlock>(), issues, 0);
        if (geometry.Length <= Epsilon)
            return new MotionPlan(Array.Empty<PlannedMotionBlock>(),
                new[] { new MotionPlannerIssue(sourceLine, "FEED_HOLD_SEGMENT_EMPTY", "No remaining segment distance is available for controlled deceleration.") }, 0);
        var profile = options.CurveType == MotionCurveType.SCurve
            ? BuildSCurve(geometry.Length, currentVelocity, 0, currentVelocity, geometry.Amax,
                geometry.Jmax, options.SamplePeriodSeconds)
            : BuildTrapezoid(geometry.Length, currentVelocity, 0, currentVelocity,
                geometry.Amax, options.SamplePeriodSeconds);
        if (profile is null)
            return new MotionPlan(Array.Empty<PlannedMotionBlock>(),
                new[] { new MotionPlannerIssue(sourceLine, "FEED_HOLD_DISTANCE_INSUFFICIENT",
                    "The remaining canonical segment is too short for the configured controlled deceleration.") }, 0);
        var dx = segmentEnd.X - current.X;
        var dy = segmentEnd.Y - current.Y;
        var dz = segmentEnd.Z - current.Z;
        var da = (segmentEnd.A ?? 0) - (current.A ?? 0);
        var samples = profile.Samples.Select(sample =>
        {
            var ratio = Math.Clamp(sample.S / geometry.Length, 0, 1);
            return new MotionPlanSample(sample.T, sample.S, sample.V, sample.A,
                new ToolpathPosition(current.X + dx * ratio, current.Y + dy * ratio,
                    current.Z + dz * ratio, current.A.HasValue || segmentEnd.A.HasValue
                        ? (current.A ?? 0) + da * ratio : null), sourceLine,
                geometry.RotaryOnly ? "deg" : "mm", geometry.RotaryOnly ? "deg/s" : "mm/s",
                geometry.RotaryOnly ? "deg/s²" : "mm/s²");
        }).ToArray();
        return new MotionPlan(new[] { new PlannedMotionBlock(sourceLine, -1, current, segmentEnd,
            geometry.Length, profile.Duration, currentVelocity, 0, samples,
            geometry.RotaryOnly ? "deg" : "mm", geometry.RotaryOnly ? "deg/s" : "mm/s") },
            Array.Empty<MotionPlannerIssue>(), profile.Duration);
    }

    private static Geometry? BuildGeometry(ExternalGCodeMove move, MotionPlannerOptions options,
        List<MotionPlannerIssue> issues)
    {
        var dx = move.End.X - move.Start.X;
        var dy = move.End.Y - move.Start.Y;
        var dz = move.End.Z - move.Start.Z;
        var da = (move.End.A ?? 0) - (move.Start.A ?? 0);
        if (!double.IsFinite(dx) || !double.IsFinite(dy) || !double.IsFinite(dz) || !double.IsFinite(da))
        { issues.Add(new(move.SourceLine, "GEOMETRY_NON_FINITE", "Move geometry must be finite.")); return null; }

        var xyz = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        if (!double.IsFinite(xyz))
        { issues.Add(new(move.SourceLine, "GEOMETRY_NON_FINITE", "Linear path length overflowed finite numeric range.")); return null; }
        var rotary = Math.Abs(da) > Epsilon;
        if (rotary && (!options.FourAxisEnabled || !options.AAxisEnabled))
        { issues.Add(new(move.SourceLine, "A_AXIS_DISABLED", "A-axis motion is rejected while the machine is configured for three axes or A is disabled.")); return null; }

        var aOnly = rotary && xyz <= Epsilon;
        if (rotary && !aOnly && (!options.RotaryRadiusMm.HasValue ||
            !double.IsFinite(options.RotaryRadiusMm.Value) || options.RotaryRadiusMm.Value <= 0))
        { issues.Add(new(move.SourceLine, "ROTARY_RADIUS_REQUIRED", "Simultaneous XYZ+A motion requires an explicitly entered positive rotary radius in millimetres.")); return null; }

        var aScale = aOnly ? 1d : rotary ? options.RotaryRadiusMm!.Value * Math.PI / 180d : 0d;
        var aEquivalent = Math.Abs(da) * aScale;
        var length = aOnly ? Math.Abs(da) : Math.Sqrt(xyz * xyz + aEquivalent * aEquivalent);
        if (!double.IsFinite(length))
        { issues.Add(new(move.SourceLine, "GEOMETRY_NON_FINITE", "Combined linear/rotary path length overflowed finite numeric range.")); return null; }
        if (length <= Epsilon)
            return new Geometry(0, new double[4], double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity, false);

        var direction = aOnly
            ? new[] { 0d, 0d, 0d, Math.Sign(da) }
            : new[] { dx / length, dy / length, dz / length, rotary ? da * aScale / length : 0d };
        var vmax = double.PositiveInfinity;
        var amax = double.PositiveInfinity;
        var jmax = double.PositiveInfinity;
        var axes = new[] { MotionAxis.X, MotionAxis.Y, MotionAxis.Z, MotionAxis.A };
        for (var axis = 0; axis < 4; axis++)
        {
            var component = Math.Abs(direction[axis]);
            if (component <= Epsilon) continue;
            if (!options.AxisLimits.TryGetValue(axes[axis], out var limits) || !Valid(limits))
            { issues.Add(new(move.SourceLine, "AXIS_LIMITS_REQUIRED", $"Explicit positive velocity, acceleration and jerk limits are required for {axes[axis]}.")); return null; }
            var scale = axis == 3 && !aOnly ? aScale : 1d;
            vmax = Math.Min(vmax, limits.MaximumVelocity * scale / component);
            amax = Math.Min(amax, limits.MaximumAcceleration * scale / component);
            jmax = Math.Min(jmax, limits.MaximumJerk * scale / component);
            var start = axis switch { 0 => move.Start.X, 1 => move.Start.Y, 2 => move.Start.Z, _ => move.Start.A ?? 0 };
            var end = axis switch { 0 => move.End.X, 1 => move.End.Y, 2 => move.End.Z, _ => move.End.A ?? 0 };
            if ((limits.Minimum.HasValue && (start < limits.Minimum.Value || end < limits.Minimum.Value)) ||
                (limits.Maximum.HasValue && (start > limits.Maximum.Value || end > limits.Maximum.Value)))
            { issues.Add(new(move.SourceLine, "SOFT_LIMIT", $"{axes[axis]} endpoint exceeds configured planner bounds.")); return null; }
        }
        var feed = move.Kind == ToolpathMoveKind.Rapid ? vmax :
            move.FeedRate > 0 && double.IsFinite(move.FeedRate) ? move.FeedRate / 60d : 0;
        if (feed <= 0 || !double.IsFinite(feed))
        { issues.Add(new(move.SourceLine, "FEED_REQUIRED", "A positive finite feed rate is required for every cutting move.")); return null; }
        return new Geometry(length, direction, Math.Min(vmax, feed), amax, jmax, aOnly);
    }

    private static bool HasMandatoryStopBetween(ExternalGCodeProgram program, int current, int next,
        MotionPlannerOptions options) =>
        program.Lines.Any(line => line.LineNumber >= current && line.LineNumber < next &&
            (line.ProgramStopCode == 0 || (line.ProgramStopCode == 1 && options.OptionalStopEnabled) ||
             options.MandatoryStopSourceLines.Contains(line.LineNumber)));

    private static double JunctionSpeed(Geometry left, Geometry right, double deviation)
    {
        if (left.Length <= Epsilon || right.Length <= Epsilon || left.RotaryOnly != right.RotaryOnly) return 0;
        var dot = Math.Clamp(left.Direction.Zip(right.Direction, (a, b) => a * b).Sum(), -1, 1);
        if (dot >= 1 - 1e-8) return Math.Min(left.Vmax, right.Vmax);
        if (dot <= -1 + 1e-8) return 0;
        var sinHalf = Math.Sqrt(Math.Max(0, (1 - dot) / 2));
        if (sinHalf <= Epsilon) return Math.Min(left.Vmax, right.Vmax);
        var acceleration = Math.Min(left.Amax, right.Amax);
        var corner = Math.Sqrt(Math.Max(0, acceleration * deviation * (1 - sinHalf) / sinHalf));
        return Math.Min(corner, Math.Min(left.Vmax, right.Vmax));
    }

    private static Profile? BuildTrapezoid(double length, double entry, double exit, double vmax,
        double acceleration, double samplePeriod)
    {
        if (length <= Epsilon) return new(0, new[] { (0d, 0d, 0d, 0d) });
        var low = Math.Max(entry, exit);
        double TransitionDistance(double peak) =>
            (peak * peak - entry * entry) / (2 * acceleration) +
            (peak * peak - exit * exit) / (2 * acceleration);
        if (TransitionDistance(low) > length + 1e-7) return null;
        var high = Math.Max(low, vmax);
        if (TransitionDistance(high) > length)
        {
            for (var i = 0; i < 80; i++)
            {
                var mid = (low + high) / 2;
                if (TransitionDistance(mid) <= length) low = mid; else high = mid;
            }
            high = low;
        }
        var peakVelocity = high;
        var accelTime = Math.Max(0, (peakVelocity - entry) / acceleration);
        var decelTime = Math.Max(0, (peakVelocity - exit) / acceleration);
        var accelDistance = (peakVelocity * peakVelocity - entry * entry) / (2 * acceleration);
        var decelDistance = (peakVelocity * peakVelocity - exit * exit) / (2 * acceleration);
        var cruiseDistance = Math.Max(0, length - accelDistance - decelDistance);
        var cruiseTime = peakVelocity > Epsilon ? cruiseDistance / peakVelocity : 0;
        var duration = accelTime + cruiseTime + decelTime;
        if (!double.IsFinite(duration) || duration / samplePeriod > MaximumSamplesPerMove) return null;
        var count = Math.Max(1, (int)Math.Ceiling(duration / samplePeriod));
        var samples = new List<(double T, double S, double V, double A)>(count + 1);
        for (var i = 0; i <= count; i++)
        {
            var t = i == count ? duration : Math.Min(duration, i * samplePeriod);
            double distance, velocity, accel;
            if (t <= accelTime)
            {
                accel = acceleration; velocity = entry + acceleration * t;
                distance = entry * t + 0.5 * acceleration * t * t;
            }
            else if (t <= accelTime + cruiseTime)
            {
                var tc = t - accelTime; accel = 0; velocity = peakVelocity;
                distance = accelDistance + peakVelocity * tc;
            }
            else
            {
                var td = t - accelTime - cruiseTime; accel = -acceleration;
                velocity = Math.Max(exit, peakVelocity - acceleration * td);
                distance = accelDistance + cruiseDistance + peakVelocity * td - 0.5 * acceleration * td * td;
            }
            if (i == count) { distance = length; velocity = exit; accel = 0; }
            samples.Add((t, distance, velocity, accel));
        }
        return new(duration, samples);
    }

    private static Profile? BuildSCurve(double length, double entry, double exit, double vmax,
        double acceleration, double jerk, double samplePeriod)
    {
        if (length <= Epsilon) return new(0, new[] { (0d, 0d, 0d, 0d) });
        (List<Phase> Phases, double Distance, double Duration) Transitions(double peak)
        {
            var phases = new List<Phase>();
            var distance = 0d;
            var duration = 0d;
            void AddTransition(double from, double to, double sign)
            {
                var dv = Math.Abs(to - from);
                if (dv <= Epsilon) return;
                var tjLimit = acceleration / jerk;
                var threshold = acceleration * tjLimit;
                var tj = dv >= threshold ? tjLimit : Math.Sqrt(dv / jerk);
                var ta = Math.Max(0, dv / Math.Max(jerk * tj, Epsilon) - tj);
                var local = new List<Phase> { new(tj, sign * jerk) };
                if (ta > Epsilon) local.Add(new(ta, 0));
                local.Add(new(tj, -sign * jerk));
                var state = Integrate(local, 0, from, 0);
                phases.AddRange(local);
                distance += state.S;
                duration += state.T;
            }
            AddTransition(entry, peak, 1);
            AddTransition(peak, exit, -1);
            return (phases, distance, duration);
        }

        var low = Math.Max(entry, exit);
        var lowTransition = Transitions(low);
        if (lowTransition.Distance > length + 1e-7) return null;
        var high = Math.Max(low, vmax);
        if (Transitions(high).Distance > length)
        {
            for (var i = 0; i < 80; i++)
            {
                var mid = (low + high) / 2;
                if (Transitions(mid).Distance <= length) low = mid; else high = mid;
            }
            high = low;
        }
        var chosen = Transitions(high);
        var cruiseDistance = Math.Max(0, length - chosen.Distance);
        var cruiseTime = high > Epsilon ? cruiseDistance / high : 0;
        var phases = new List<Phase>();
        var accel = TransitionPhases(entry, high, acceleration, jerk, 1);
        var decel = TransitionPhases(high, exit, acceleration, jerk, -1);
        phases.AddRange(accel);
        if (cruiseTime > Epsilon) phases.Add(new(cruiseTime, 0));
        phases.AddRange(decel);
        return SamplePhases(length, entry, phases, acceleration, high, samplePeriod, trapezoid: false);
    }

    private static List<Phase> TransitionPhases(double from, double to, double acceleration,
        double jerk, double sign)
    {
        var dv = Math.Abs(to - from);
        if (dv <= Epsilon) return new();
        var tjLimit = acceleration / jerk;
        var tj = dv >= acceleration * tjLimit ? tjLimit : Math.Sqrt(dv / jerk);
        var ta = Math.Max(0, dv / Math.Max(jerk * tj, Epsilon) - tj);
        var phases = new List<Phase> { new(tj, sign * jerk) };
        if (ta > Epsilon) phases.Add(new(ta, 0));
        phases.Add(new(tj, -sign * jerk));
        return phases;
    }

    private static Profile? SamplePhases(double length, double entry, IReadOnlyList<Phase> phases,
        double accelerationLimit, double peak, double samplePeriod, bool trapezoid)
    {
        var duration = phases.Sum(x => x.Duration);
        if (!double.IsFinite(duration) || duration / samplePeriod > MaximumSamplesPerMove) return null;
        var samples = new List<(double T, double S, double V, double A)> { (0, 0, entry, 0) };
        var state = (T: 0d, S: 0d, V: entry, A: 0d);
        var nextSample = samplePeriod;
        foreach (var phase in phases)
        {
            var elapsed = 0d;
            while (elapsed < phase.Duration - Epsilon)
            {
                var dt = Math.Min(phase.Duration - elapsed, Math.Max(Epsilon, nextSample - state.T));
                var sNext = state.S + state.V * dt + 0.5 * state.A * dt * dt + phase.Jerk * dt * dt * dt / 6d;
                var vNext = state.V + state.A * dt + 0.5 * phase.Jerk * dt * dt;
                var aNext = state.A + phase.Jerk * dt;
                state = (state.T + dt, sNext, vNext, aNext);
                elapsed += dt;
                if (state.T + Epsilon >= nextSample || elapsed >= phase.Duration - Epsilon)
                {
                    samples.Add(state);
                    while (nextSample <= state.T + Epsilon) nextSample += samplePeriod;
                }
            }
        }
        if (samples.Count == 0 || samples[^1].T < duration - Epsilon)
            samples.Add((duration, length, 0, 0));
        samples[^1] = (duration, length, 0, 0);
        return new(duration, samples);
    }

    private static (double T, double S, double V, double A) Integrate(
        IReadOnlyList<Phase> phases, double startTime, double startVelocity, double startDistance)
    {
        var t = startTime; var s = startDistance; var v = startVelocity; var a = 0d;
        foreach (var phase in phases)
        {
            var dt = phase.Duration;
            s += v * dt + 0.5 * a * dt * dt + phase.Jerk * dt * dt * dt / 6;
            v += a * dt + 0.5 * phase.Jerk * dt * dt;
            a += phase.Jerk * dt;
            t += dt;
        }
        return (t, s, v, a);
    }

    private static bool Valid(AxisKinematicLimits value) =>
        double.IsFinite(value.MaximumVelocity) && value.MaximumVelocity > 0 &&
        double.IsFinite(value.MaximumAcceleration) && value.MaximumAcceleration > 0 &&
        double.IsFinite(value.MaximumJerk) && value.MaximumJerk > 0 &&
        (!value.Minimum.HasValue || double.IsFinite(value.Minimum.Value)) &&
        (!value.Maximum.HasValue || double.IsFinite(value.Maximum.Value)) &&
        (!value.Minimum.HasValue || !value.Maximum.HasValue || value.Minimum.Value <= value.Maximum.Value);
}
