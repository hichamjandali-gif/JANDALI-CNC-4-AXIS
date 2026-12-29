using System.Text;

namespace JandaliCnc4Axis.Core.Controllers.Grbl;

/// <summary>
/// Non-motion GRBL realtime control and status client. Homing is simulation-only;
/// all physical I/O remains blocked until the separately reviewed Phase 16 gate.
/// </summary>
public sealed class GrblControllerClient : IAsyncDisposable
{
    private readonly IGrblTransport _transport;
    private readonly GrblProtocolParser _parser;
    private readonly SemaphoreSlim _io = new(1, 1);

    public GrblControllerClient(IGrblTransport transport, GrblBoardProfile profile)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        _parser = new GrblProtocolParser(profile);
    }

    public bool IsBenchMode => _transport.IsIsolated;
    public string TransportName => _transport.Name;

    public Task<ControllerOperationResult> ConnectAsync(CancellationToken cancellationToken = default) =>
        _transport.OpenAsync(cancellationToken);

    public Task DisconnectAsync(CancellationToken cancellationToken = default) =>
        _transport.CloseAsync(cancellationToken);

    public async Task<GrblProtocolMessage?> PollStatusAsync(CancellationToken cancellationToken = default)
    {
        await _io.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _transport.WriteAsync(new byte[] { (byte)'?' }, cancellationToken).ConfigureAwait(false);
            return await ReadUntilAsync(m => m.Kind == GrblMessageKind.Status, cancellationToken).ConfigureAwait(false);
        }
        finally { _io.Release(); }
    }

    public Task SendFeedHoldAsync(CancellationToken cancellationToken = default) =>
        SendRealtimeAsync(GrblRealtimeCommand.FeedHold, cancellationToken);

    public Task SendCycleStartAsync(CancellationToken cancellationToken = default) =>
        SendRealtimeAsync(GrblRealtimeCommand.CycleStart, cancellationToken);

    public Task SendSoftResetAsync(CancellationToken cancellationToken = default) =>
        SendRealtimeAsync(GrblRealtimeCommand.SoftReset, cancellationToken);

    public async Task<ControllerOperationResult> HomeAsync(CancellationToken cancellationToken = default)
    {
        if (!_transport.IsIsolated)
            return ControllerOperationResult.Failure("PHYSICAL_MOTION_LOCKED",
                "GRBL $H initiates physical homing and is blocked until Phase 16 safety authorization.");
        await _transport.WriteAsync(Encoding.ASCII.GetBytes("$H\n"), cancellationToken).ConfigureAwait(false);
        var response = await ReadUntilAsync(m => m.Kind is GrblMessageKind.Ok or GrblMessageKind.Alarm or GrblMessageKind.Error,
            cancellationToken).ConfigureAwait(false);
        return response?.Kind == GrblMessageKind.Ok
            ? ControllerOperationResult.Success("Loopback homing command simulated; no physical movement.")
            : ControllerOperationResult.Failure("HOME_SIMULATION_FAILED", response?.Raw ?? "No response.");
    }

    public async Task<GrblProtocolMessage?> ReadMessageAsync(CancellationToken cancellationToken = default)
    {
        var line = await _transport.ReadLineAsync(cancellationToken).ConfigureAwait(false);
        return line is null ? null : _parser.Parse(line);
    }

    private async Task SendRealtimeAsync(GrblRealtimeCommand command, CancellationToken cancellationToken)
    {
        var value = command switch
        {
            GrblRealtimeCommand.StatusQuery => (byte)'?',
            GrblRealtimeCommand.FeedHold => (byte)'!',
            GrblRealtimeCommand.CycleStart => (byte)'~',
            GrblRealtimeCommand.SoftReset => (byte)0x18,
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };
        await _transport.WriteAsync(new[] { value }, cancellationToken).ConfigureAwait(false);
    }

    private async Task<GrblProtocolMessage?> ReadUntilAsync(
        Func<GrblProtocolMessage, bool> predicate, CancellationToken cancellationToken)
    {
        while (true)
        {
            var line = await _transport.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (line is null) return null;
            var parsed = _parser.Parse(line);
            if (predicate(parsed) || parsed.Kind is GrblMessageKind.Alarm or GrblMessageKind.Error)
                return parsed;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _transport.DisposeAsync().ConfigureAwait(false);
        _io.Dispose();
    }
}
