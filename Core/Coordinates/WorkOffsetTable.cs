namespace JandaliCnc4Axis.Core.Coordinates;

public enum WorkCoordinateSystem { G54, G55, G56, G57, G58, G59 }

public sealed record WorkOffset(double X, double Y, double Z, double A)
{
    public WorkOffset Validate()
    {
        if (!double.IsFinite(X) || !double.IsFinite(Y) || !double.IsFinite(Z) || !double.IsFinite(A))
            throw new ArgumentException("Work offsets must contain finite values.");
        return this;
    }
}

public sealed class WorkOffsetTable
{
    private readonly Dictionary<WorkCoordinateSystem, WorkOffset> _offsets = Enum
        .GetValues<WorkCoordinateSystem>().ToDictionary(x => x, _ => new WorkOffset(0, 0, 0, 0));

    public void Set(WorkCoordinateSystem system, WorkOffset offset)
    {
        ArgumentNullException.ThrowIfNull(offset);
        _offsets[system] = offset.Validate();
    }

    public WorkOffset Get(WorkCoordinateSystem system) => _offsets[system];

    public WorkOffset ProgramToMachine(WorkCoordinateSystem system, WorkOffset programmed)
    {
        ArgumentNullException.ThrowIfNull(programmed);
        var offset = Get(system);
        return new WorkOffset(programmed.X + offset.X, programmed.Y + offset.Y,
            programmed.Z + offset.Z, programmed.A + offset.A);
    }

    public IReadOnlyDictionary<WorkCoordinateSystem, WorkOffset> Snapshot() =>
        new Dictionary<WorkCoordinateSystem, WorkOffset>(_offsets);
}
