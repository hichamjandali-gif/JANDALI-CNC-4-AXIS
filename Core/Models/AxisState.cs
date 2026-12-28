namespace JandaliCnc4Axis.Core.Models;

public sealed record AxisState
{
    public AxisId Axis { get; }
    public double Position { get; private init; }
    public double Minimum { get; }
    public double Maximum { get; }
    public bool IsEnabled { get; }

    public AxisState(AxisId axis, double position = 0, double minimum = -1000,
        double maximum = 1000, bool isEnabled = true)
    {
        if (!double.IsFinite(position) || !double.IsFinite(minimum) || !double.IsFinite(maximum))
            throw new ArgumentOutOfRangeException(nameof(position), "Axis values must be finite.");
        if (minimum >= maximum)
            throw new ArgumentException("Minimum must be lower than maximum.");

        Axis = axis;
        Minimum = minimum;
        Maximum = maximum;
        IsEnabled = isEnabled;
        Position = Math.Clamp(position, minimum, maximum);

        if (Position != position)
            throw new ArgumentOutOfRangeException(nameof(position), "Initial position is outside soft limits.");
    }

    public bool TryMove(double delta, out AxisState next)
    {
        next = this;
        if (!IsEnabled || !double.IsFinite(delta))
            return false;

        var target = Position + delta;
        if (!double.IsFinite(target) || target < Minimum || target > Maximum)
            return false;

        next = this with { Position = target };
        return true;
    }

    public AxisState Zero() => Minimum <= 0 && Maximum >= 0
        ? this with { Position = 0 }
        : throw new InvalidOperationException("Zero is outside this axis soft limits.");
}
