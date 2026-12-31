namespace JandaliCnc4Axis.Core.Cam;

public enum MotionAxis { X, Y, Z, A }

public sealed record AxisKinematicLimits(double MaximumVelocity, double MaximumAcceleration,
    double MaximumJerk, double? Minimum = null, double? Maximum = null);

public sealed record MotionPlannerOptions
{
    public IReadOnlyDictionary<MotionAxis, AxisKinematicLimits> AxisLimits { get; init; } =
        new Dictionary<MotionAxis, AxisKinematicLimits>();
    public bool FourAxisEnabled { get; init; }
    public bool AAxisEnabled { get; init; }
    public double? RotaryRadiusMm { get; init; }
    public double SamplePeriodSeconds { get; init; } = 0.01;
}

public sealed record MotionPlannerIssue(int? SourceLine, string Code, string Message);

public sealed record MotionPlanSample(double TimeSeconds, double PathDistanceMm,
    double VelocityMmPerSecond, double AccelerationMmPerSecondSquared,
    ToolpathPosition Position, int SourceLine);

public sealed record PlannedMotionBlock(int SourceLine, int CanonicalMoveIndex,
    ToolpathPosition Start, ToolpathPosition End, double PathLengthMm,
    double DurationSeconds, double EntryVelocity, double ExitVelocity,
    IReadOnlyList<MotionPlanSample> Samples);

public sealed record MotionPlan(IReadOnlyList<PlannedMotionBlock> Blocks,
    IReadOnlyList<MotionPlannerIssue> Issues, double TotalDurationSeconds)
{
    public bool IsValid => Issues.Count == 0 && Blocks.Count > 0;
}

/// <summary>
/// First deterministic, offline trapezoidal planner foundation. It computes a conservative
/// scalar profile per canonical move. It never communicates with controllers or hardware.
/// Look-ahead, jerk-limited profiles and coordinated rotary mapping are deliberately separate
/// subsequent increments; rotary moves are rejected until those semantics are enabled.
/// </summary>
public static class MotionPlanner
{
    private const double Epsilon = 1e-9;

    public static MotionPlan Plan(ExternalGCodeProgram? program, MotionPlannerOptions? options)
    {
        var issues = new List<MotionPlannerIssue>();
        var blocks = new List<PlannedMotionBlock>();
        if (program is null || !program.IsValid)
            return new MotionPlan(blocks, new[] { new MotionPlannerIssue(null, "PROGRAM_INVALID", "A valid interpreted program is required.") }, 0);
        if (options is null || !double.IsFinite(options.SamplePeriodSeconds) ||
            options.SamplePeriodSeconds <= 0 || options.SamplePeriodSeconds > 1)
            return new MotionPlan(blocks, new[] { new MotionPlannerIssue(null, "OPTIONS_INVALID", "Sample period must be finite and in (0, 1] seconds.") }, 0);

        double elapsed = 0;
        for (var index = 0; index < program.Moves.Count; index++)
        {
            var move = program.Moves[index];
            var delta = new[] { move.End.X - move.Start.X, move.End.Y - move.Start.Y,
                move.End.Z - move.Start.Z };
            var deltaA = (move.End.A ?? 0) - (move.Start.A ?? 0);
            if (Math.Abs(deltaA) > Epsilon)
            {
                issues.Add(new(move.SourceLine, "ROTARY_NOT_YET_SUPPORTED",
                    "A-axis motion is intentionally blocked in this planner increment; explicit rotary kinematics are required."));
                continue;
            }

            var length = Math.Sqrt(delta.Sum(value => value * value));
            if (!double.IsFinite(length))
            {
                issues.Add(new(move.SourceLine, "GEOMETRY_NON_FINITE", "Move geometry is not finite."));
                continue;
            }
            if (length <= Epsilon)
            {
                blocks.Add(new(move.SourceLine, index, move.Start, move.End, 0, 0, 0, 0,
                    new[] { new MotionPlanSample(elapsed, 0, 0, 0, move.End, move.SourceLine) }));
                continue;
            }

            var components = new[] { MotionAxis.X, MotionAxis.Y, MotionAxis.Z };
            double vmax = double.PositiveInfinity, amax = double.PositiveInfinity;
            var valid = true;
            for (var axis = 0; axis < 3; axis++)
            {
                var component = Math.Abs(delta[axis] / length);
                if (component <= Epsilon) continue;
                if (!options.AxisLimits.TryGetValue(components[axis], out var limits) ||
                    !Valid(limits))
                {
                    issues.Add(new(move.SourceLine, "AXIS_LIMITS_REQUIRED",
                        $"Explicit positive velocity, acceleration and jerk limits are required for {components[axis]}."));
                    valid = false;
                    continue;
                }
                vmax = Math.Min(vmax, limits.MaximumVelocity / component);
                amax = Math.Min(amax, limits.MaximumAcceleration / component);
                if (limits.Minimum.HasValue && (new[] { move.Start.X, move.Start.Y, move.Start.Z }[axis] < limits.Minimum.Value ||
                    new[] { move.End.X, move.End.Y, move.End.Z }[axis] < limits.Minimum.Value) ||
                    limits.Maximum.HasValue && (new[] { move.Start.X, move.Start.Y, move.Start.Z }[axis] > limits.Maximum.Value ||
                    new[] { move.End.X, move.End.Y, move.End.Z }[axis] > limits.Maximum.Value))
                {
                    issues.Add(new(move.SourceLine, "SOFT_LIMIT", $"{components[axis]} endpoint exceeds configured planner bounds."));
                    valid = false;
                }
            }
            if (!valid || !double.IsFinite(vmax) || !double.IsFinite(amax)) continue;

            var feedLimit = move.Kind == ToolpathMoveKind.Rapid ? vmax :
                move.FeedRate > 0 && double.IsFinite(move.FeedRate) ? move.FeedRate / 60d : 0;
            if (feedLimit <= 0)
            {
                issues.Add(new(move.SourceLine, "FEED_REQUIRED", "A positive finite feed rate is required for this move."));
                continue;
            }
            var peak = Math.Min(vmax, feedLimit);
            var accelDistance = peak * peak / (2 * amax);
            var decelDistance = accelDistance;
            var cruiseDistance = length - accelDistance - decelDistance;
            if (cruiseDistance < 0)
            {
                peak = Math.Sqrt(length * amax);
                accelDistance = decelDistance = length / 2;
                cruiseDistance = 0;
            }
            var accelTime = peak / amax;
            var cruiseTime = cruiseDistance > 0 ? cruiseDistance / peak : 0;
            var duration = 2 * accelTime + cruiseTime;
            if (!double.IsFinite(duration) || duration <= 0)
            {
                issues.Add(new(move.SourceLine, "PROFILE_INVALID", "Could not produce a finite trapezoidal profile."));
                continue;
            }

            var samples = new List<MotionPlanSample>();
            var count = Math.Max(1, (int)Math.Ceiling(duration / options.SamplePeriodSeconds));
            for (var step = 0; step <= count; step++)
            {
                var t = step == count ? duration : Math.Min(duration, step * options.SamplePeriodSeconds);
                double distance, velocity, acceleration;
                if (t <= accelTime)
                {
                    acceleration = amax; velocity = amax * t; distance = 0.5 * amax * t * t;
                }
                else if (t <= accelTime + cruiseTime)
                {
                    var tc = t - accelTime;
                    acceleration = 0; velocity = peak; distance = accelDistance + peak * tc;
                }
                else
                {
                    var td = t - accelTime - cruiseTime;
                    acceleration = -amax; velocity = Math.Max(0, peak - amax * td);
                    distance = accelDistance + cruiseDistance + peak * td - 0.5 * amax * td * td;
                }
                if (step == count) { distance = length; velocity = 0; acceleration = 0; }
                var ratio = Math.Clamp(distance / length, 0, 1);
                var position = new ToolpathPosition(
                    move.Start.X + delta[0] * ratio,
                    move.Start.Y + delta[1] * ratio,
                    move.Start.Z + delta[2] * ratio,
                    move.Start.A);
                samples.Add(new MotionPlanSample(elapsed + t, distance, velocity, acceleration, position, move.SourceLine));
            }
            blocks.Add(new(move.SourceLine, index, move.Start, move.End, length, duration, 0, 0, samples));
            elapsed += duration;
        }
        return new MotionPlan(blocks, issues, elapsed);
    }

    private static bool Valid(AxisKinematicLimits value) =>
        double.IsFinite(value.MaximumVelocity) && value.MaximumVelocity > 0 &&
        double.IsFinite(value.MaximumAcceleration) && value.MaximumAcceleration > 0 &&
        double.IsFinite(value.MaximumJerk) && value.MaximumJerk > 0 &&
        (!value.Minimum.HasValue || double.IsFinite(value.Minimum.Value)) &&
        (!value.Maximum.HasValue || double.IsFinite(value.Maximum.Value)) &&
        (!value.Minimum.HasValue || !value.Maximum.HasValue || value.Minimum.Value <= value.Maximum.Value);
}
