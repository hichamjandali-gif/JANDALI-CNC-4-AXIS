namespace JandaliCnc4Axis.Core.Controllers;

/// <summary>
/// Deterministic in-memory controller for offline tests. It never opens a port or sends hardware data.
/// Faults are injected one operation at a time.
/// </summary>
public sealed class OfflineMockControllerAdapter : IControllerAdapter
{
    private readonly object _sync = new();
    private readonly Queue<MockControllerFault> _faults = new();
    private ControllerConnectionState _connectionState = ControllerConnectionState.Disconnected;
    private bool _feedHoldActive;
    private string? _alarm;

    public string Name => "Offline Mock Controller";

    public ControllerConnectionState ConnectionState
    {
        get { lock (_sync) return _connectionState; }
    }

    public void InjectNextFault(MockControllerFault fault)
    {
        if (fault == MockControllerFault.None) return;
        lock (_sync) _faults.Enqueue(fault);
    }

    public void RaiseAlarm(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            throw new ArgumentException("Alarm message is required.", nameof(message));
        lock (_sync) _alarm = message.Trim();
    }

    public void SimulateConnectionLoss()
    {
        lock (_sync) _connectionState = ControllerConnectionState.Faulted;
    }

    public Task<ControllerOperationResult> ConnectAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_sync)
        {
            _connectionState = ControllerConnectionState.Connecting;
            var fault = TakeFault();
            if (fault != MockControllerFault.None)
            {
                _connectionState = ControllerConnectionState.Faulted;
                return Task.FromResult(FaultResult(fault));
            }

            _connectionState = ControllerConnectionState.Connected;
            return Task.FromResult(ControllerOperationResult.Success("Offline mock connected."));
        }
    }

    public Task<ControllerOperationResult> DisconnectAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_sync)
        {
            _connectionState = ControllerConnectionState.Disconnected;
            _feedHoldActive = false;
            return Task.FromResult(ControllerOperationResult.Success("Offline mock disconnected."));
        }
    }

    public Task<(ControllerOperationResult Result, ControllerSnapshot? Snapshot)> GetStatusAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_sync)
        {
            if (_connectionState != ControllerConnectionState.Connected)
                return Task.FromResult((ControllerOperationResult.Failure("NOT_CONNECTED",
                    "Controller is not connected."), (ControllerSnapshot?)null));

            var fault = TakeFault();
            if (fault != MockControllerFault.None)
            {
                if (fault == MockControllerFault.ConnectionLoss)
                    _connectionState = ControllerConnectionState.Faulted;
                return Task.FromResult((FaultResult(fault), (ControllerSnapshot?)null));
            }

            var machineState = _alarm is not null
                ? ControllerMachineState.Alarm
                : _feedHoldActive ? ControllerMachineState.Hold : ControllerMachineState.Idle;
            var snapshot = new ControllerSnapshot(_connectionState, machineState, true,
                _feedHoldActive, _alarm, DateTimeOffset.UtcNow);
            return Task.FromResult((ControllerOperationResult.Success("Status received."), (ControllerSnapshot?)snapshot));
        }
    }

    public Task<ControllerOperationResult> FeedHoldAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_sync)
        {
            if (_connectionState != ControllerConnectionState.Connected)
                return Task.FromResult(ControllerOperationResult.Failure("NOT_CONNECTED",
                    "Feed hold requires a connected controller."));
            _feedHoldActive = true;
            return Task.FromResult(ControllerOperationResult.Success("Offline feed hold applied."));
        }
    }

    public Task<ControllerOperationResult> ResetAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_sync)
        {
            if (_connectionState != ControllerConnectionState.Connected)
                return Task.FromResult(ControllerOperationResult.Failure("NOT_CONNECTED",
                    "Reset requires a connected controller."));
            _feedHoldActive = false;
            _alarm = null;
            return Task.FromResult(ControllerOperationResult.Success("Offline controller state reset."));
        }
    }

    private MockControllerFault TakeFault() =>
        _faults.Count == 0 ? MockControllerFault.None : _faults.Dequeue();

    private static ControllerOperationResult FaultResult(MockControllerFault fault) => fault switch
    {
        MockControllerFault.ConnectionLoss => ControllerOperationResult.Failure(
            "CONNECTION_LOST", "Simulated controller connection loss."),
        MockControllerFault.Timeout => ControllerOperationResult.Failure(
            "TIMEOUT", "Simulated controller response timeout."),
        MockControllerFault.PartialResponse => ControllerOperationResult.Failure(
            "PARTIAL_RESPONSE", "Simulated incomplete controller response."),
        _ => ControllerOperationResult.Success()
    };
}
