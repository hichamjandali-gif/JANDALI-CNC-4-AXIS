namespace JandaliCnc4Axis.Core.Models;

public sealed record MachineState
{
    public IReadOnlyDictionary<AxisId, AxisState> Axes { get; }
    public bool IsSimulation { get; }
    public bool IsEmergencyStopActive { get; }

    public MachineState(IEnumerable<AxisState> axes, bool isSimulation = true,
        bool isEmergencyStopActive = false)
    {
        ArgumentNullException.ThrowIfNull(axes);
        var map = axes.ToDictionary(axis => axis.Axis);
        if (map.Count == 0)
            throw new ArgumentException("At least one axis must be configured.", nameof(axes));

        Axes = map;
        IsSimulation = isSimulation;
        IsEmergencyStopActive = isEmergencyStopActive;
    }

    public static MachineState CreateFourAxisSimulation(double minimum = -1000, double maximum = 1000) =>
        new(new[]
        {
            new AxisState(AxisId.X, minimum: minimum, maximum: maximum),
            new AxisState(AxisId.Y, minimum: minimum, maximum: maximum),
            new AxisState(AxisId.Z, minimum: minimum, maximum: maximum),
            new AxisState(AxisId.A, minimum: minimum, maximum: maximum)
        });

    public bool TryJog(AxisId axis, double delta, out MachineState next)
    {
        next = this;
        if (IsEmergencyStopActive || !IsSimulation || !Axes.TryGetValue(axis, out var current))
            return false;
        if (!current.TryMove(delta, out var moved))
            return false;

        var updated = Axes.ToDictionary(pair => pair.Key, pair => pair.Value);
        updated[axis] = moved;
        next = new MachineState(updated.Values, IsSimulation, IsEmergencyStopActive);
        return true;
    }

    public MachineState SetEmergencyStop(bool active) =>
        new(Axes.Values, IsSimulation, active);

    public MachineState ZeroAll() =>
        new(Axes.Values.Select(axis => axis.Zero()), IsSimulation, IsEmergencyStopActive);
}
