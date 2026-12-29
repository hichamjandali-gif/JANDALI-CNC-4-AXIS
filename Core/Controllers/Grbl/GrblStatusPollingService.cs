namespace JandaliCnc4Axis.Core.Controllers.Grbl;

/// <summary>Periodic read-only status polling. It sends only the GRBL realtime '?' query.</summary>
public sealed class GrblStatusPollingService
{
    private readonly GrblControllerClient _client;

    public GrblStatusPollingService(GrblControllerClient client) =>
        _client = client ?? throw new ArgumentNullException(nameof(client));

    public async Task RunAsync(
        TimeSpan interval,
        Func<GrblProtocolMessage, CancellationToken, Task> onMessage,
        CancellationToken cancellationToken = default)
    {
        if (interval <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(interval));
        ArgumentNullException.ThrowIfNull(onMessage);

        using var timer = new PeriodicTimer(interval);
        do
        {
            var message = await _client.PollStatusAsync(cancellationToken).ConfigureAwait(false);
            if (message is not null)
                await onMessage(message, cancellationToken).ConfigureAwait(false);
        }
        while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
    }
}
