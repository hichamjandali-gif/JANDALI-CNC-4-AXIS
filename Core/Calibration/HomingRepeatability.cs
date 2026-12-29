namespace JandaliCnc4Axis.Core.Calibration;

public sealed record RepeatabilityResult(bool Passed, double Minimum, double Maximum,
    double Range, double Tolerance, string Message);

public static class HomingRepeatability
{
    public static RepeatabilityResult Evaluate(IEnumerable<double> measuredPositions, double tolerance)
    {
        ArgumentNullException.ThrowIfNull(measuredPositions);
        var values = measuredPositions.ToArray();
        if (values.Length < 2) throw new ArgumentException("At least two homing measurements are required.", nameof(measuredPositions));
        if (!double.IsFinite(tolerance) || tolerance < 0) throw new ArgumentOutOfRangeException(nameof(tolerance));
        if (values.Any(x => !double.IsFinite(x))) throw new ArgumentException("Measurements must be finite.", nameof(measuredPositions));
        var min = values.Min();
        var max = values.Max();
        var range = max - min;
        return new RepeatabilityResult(range <= tolerance, min, max, range, tolerance,
            range <= tolerance ? "Homing repeatability is within the specified tolerance." :
                "Homing repeatability exceeds tolerance; calibration acceptance is denied.");
    }
}
