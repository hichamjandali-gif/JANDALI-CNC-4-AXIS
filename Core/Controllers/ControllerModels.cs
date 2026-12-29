namespace JandaliCnc4Axis.Core.Controllers;

public enum ControllerConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    Faulted
}

public enum ControllerMachineState
{
    Unknown,
    Idle,
    Running,
    Hold,
    Alarm
}

public enum MockControllerFault
{
    None,
    ConnectionLoss,
    Timeout,
    PartialResponse
}

public sealed record ControllerOperationResult(bool IsSuccess, string Code, string Message)
{
    public static ControllerOperationResult Success(string message = "Operation completed.") =>
        new(true, "OK", message);

    public static ControllerOperationResult Failure(string code, string message) =>
        new(false, code, message);
}

public sealed record ControllerSnapshot(
    ControllerConnectionState ConnectionState,
    ControllerMachineState MachineState,
    bool IsOfflineSimulation,
    bool FeedHoldActive,
    string? Alarm,
    DateTimeOffset Timestamp);
