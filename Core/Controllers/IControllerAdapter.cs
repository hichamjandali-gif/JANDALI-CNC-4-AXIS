namespace JandaliCnc4Axis.Core.Controllers;

/// <summary>
/// Controller lifecycle and non-motion control contract.
/// Deliberately exposes no jog, move, spindle, coolant, or raw command method.
/// </summary>
public interface IControllerAdapter
{
    string Name { get; }
    ControllerConnectionState ConnectionState { get; }

    Task<ControllerOperationResult> ConnectAsync(CancellationToken cancellationToken = default);
    Task<ControllerOperationResult> DisconnectAsync(CancellationToken cancellationToken = default);
    Task<(ControllerOperationResult Result, ControllerSnapshot? Snapshot)> GetStatusAsync(
        CancellationToken cancellationToken = default);
    Task<ControllerOperationResult> FeedHoldAsync(CancellationToken cancellationToken = default);
    Task<ControllerOperationResult> ResetAsync(CancellationToken cancellationToken = default);
}
