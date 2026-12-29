namespace JandaliCnc4Axis.Core.Controllers.Grbl;

public interface IGrblTransport : IAsyncDisposable
{
    string Name { get; }
    bool IsIsolated { get; }
    bool IsOpen { get; }
    Task<ControllerOperationResult> OpenAsync(CancellationToken cancellationToken = default);
    Task CloseAsync(CancellationToken cancellationToken = default);
    Task WriteAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default);
    Task<string?> ReadLineAsync(CancellationToken cancellationToken = default);
}
