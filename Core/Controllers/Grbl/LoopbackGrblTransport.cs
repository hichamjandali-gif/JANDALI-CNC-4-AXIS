using System.Text;

namespace JandaliCnc4Axis.Core.Controllers.Grbl;

/// <summary>In-memory GRBL bench transport. It never accesses a physical device.</summary>
public sealed class LoopbackGrblTransport : IGrblTransport
{
    private readonly Queue<string> _responses = new();
    private readonly StringBuilder _commandBuffer = new();
    private readonly SemaphoreSlim _available = new(0);
    private readonly object _sync = new();
    private bool _isOpen;

    public string Name => "GRBL Loopback Bench";
    public bool IsIsolated => true;
    public bool IsOpen => _isOpen;

    public Task<ControllerOperationResult> OpenAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _isOpen = true;
        Enqueue("Grbl 1.1h ['$' for help]");
        return Task.FromResult(ControllerOperationResult.Success("Loopback bench opened."));
    }

    public Task CloseAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _isOpen = false;
        while (_available.Wait(0)) { }
        lock (_sync) { _responses.Clear(); _commandBuffer.Clear(); }
        return Task.CompletedTask;
    }

    public Task WriteAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_isOpen) throw new InvalidOperationException("Loopback transport is closed.");
        foreach (var value in data.ToArray())
        {
            switch (value)
            {
                case (byte)'?': Enqueue("<Idle|MPos:0.000,0.000,0.000|WCO:0.000,0.000,0.000|FS:0,0>"); break;
                case (byte)'!': Enqueue("<Hold:0|MPos:0.000,0.000,0.000|FS:0,0>"); break;
                case (byte)'~': Enqueue("<Idle|MPos:0.000,0.000,0.000|FS:0,0>"); break;
                case 0x18: Enqueue("Grbl 1.1h ['$' for help]"); break;
                case 0x0A:
                    if (_commandBuffer.ToString().Trim().Equals("$H", StringComparison.OrdinalIgnoreCase))
                        Enqueue("ok");
                    _commandBuffer.Clear();
                    break;
                case 0x0D: break;
                default:
                    if (value is >= 0x20 and <= 0x7E) _commandBuffer.Append((char)value);
                    break;
            }
        }
        return Task.CompletedTask;
    }

    public async Task<string?> ReadLineAsync(CancellationToken cancellationToken = default)
    {
        if (!_isOpen) return null;
        await _available.WaitAsync(cancellationToken).ConfigureAwait(false);
        lock (_sync) return _responses.Count > 0 ? _responses.Dequeue() : null;
    }

    public void InjectLine(string line) => Enqueue(line);

    private void Enqueue(string line)
    {
        lock (_sync) _responses.Enqueue(line);
        _available.Release();
    }

    public ValueTask DisposeAsync()
    {
        _available.Dispose();
        return ValueTask.CompletedTask;
    }
}
