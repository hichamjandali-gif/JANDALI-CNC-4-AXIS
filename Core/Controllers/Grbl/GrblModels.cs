namespace JandaliCnc4Axis.Core.Controllers.Grbl;

public enum GrblFirmwareFamily { Grbl11, GrblHal, FluidNc }
public enum GrblAxis { X, Y, Z, A }
public enum GrblMessageKind { Status, Ok, Error, Alarm, Startup, Message, Unknown }

public sealed record GrblBoardProfile(
    string Id,
    string DisplayName,
    GrblFirmwareFamily Firmware,
    int BaudRate,
    IReadOnlyList<GrblAxis> SupportedAxes)
{
    public bool SupportsFourthAxis => Firmware is GrblFirmwareFamily.GrblHal or GrblFirmwareFamily.FluidNc
        && SupportedAxes.Contains(GrblAxis.A);

    public static GrblBoardProfile Standard11H { get; } =
        new("grbl-1.1h-3axis", "GRBL 1.1h standard", GrblFirmwareFamily.Grbl11, 115200,
            new[] { GrblAxis.X, GrblAxis.Y, GrblAxis.Z });

    public ControllerOperationResult Validate()
    {
        if (string.IsNullOrWhiteSpace(Id) || BaudRate <= 0)
            return ControllerOperationResult.Failure("INVALID_PROFILE", "Profile ID and baud rate are required.");
        var standardAxes = new[] { GrblAxis.X, GrblAxis.Y, GrblAxis.Z };
        var extendedAxes = new[] { GrblAxis.X, GrblAxis.Y, GrblAxis.Z, GrblAxis.A };
        if (!SupportedAxes.SequenceEqual(standardAxes) && !SupportedAxes.SequenceEqual(extendedAxes))
            return ControllerOperationResult.Failure("INVALID_AXES",
                "Supported axes must be exactly X,Y,Z or X,Y,Z,A in protocol order.");
        if (SupportedAxes.Contains(GrblAxis.A) && !SupportsFourthAxis)
            return ControllerOperationResult.Failure("A_AXIS_UNSUPPORTED",
                "A axis requires an explicitly enabled grblHAL or FluidNC board profile.");
        if (SupportedAxes.Distinct().Count() != SupportedAxes.Count)
            return ControllerOperationResult.Failure("DUPLICATE_AXIS", "Axis list contains duplicates.");
        return ControllerOperationResult.Success("GRBL profile validated.");
    }
}

public sealed record GrblStatusReport(
    string State,
    IReadOnlyDictionary<GrblAxis, double>? MachinePosition,
    IReadOnlyDictionary<GrblAxis, double>? WorkPosition,
    IReadOnlyDictionary<GrblAxis, double>? WorkCoordinateOffset,
    double? FeedRate,
    double? SpindleRpm,
    string? Pins,
    string RawLine);

public sealed record GrblProtocolMessage(
    GrblMessageKind Kind,
    string Raw,
    GrblStatusReport? Status = null,
    int? NumericCode = null,
    string? Text = null);

public enum GrblRealtimeCommand { StatusQuery, FeedHold, CycleStart, SoftReset }
