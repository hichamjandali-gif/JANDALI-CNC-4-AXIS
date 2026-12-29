using System.IO.Ports;
using System.Text;

namespace JandaliCnc4Axis.Core.Controllers.Grbl;

/// <summary>
/// Physical serial implementation reserved for Phase 16 safety authorization.
/// Phase 15 hard-blocks opening and writing to physical ports.
/// </summary>
public sealed class SerialPortGrblTransport : IGrblTransport
{
    private readonly string _portName;
    private readonly int _baudRate;
    private SerialPort? _port;

    public SerialPortGrblTransport(string portName, int baudRate = 115200)
    {
        if (string.IsNullOrWhiteSpace(portName)) throw new ArgumentException("Port name is required.", nameof(portName));
        if (baudRate <= 0) throw new ArgumentOutOfRangeException(nameof(baudRate));
        _portName = portName;
        _baudRate = baudRate;
    }

    public string Name => $"Serial {_portName}";
    public bool IsIsolated => false;
    public bool IsOpen => _port?.IsOpen == true;

    public Task<ControllerOperationResult> OpenAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(ControllerOperationResult.Failure("PHYSICAL_IO_LOCKED",
            "Physical serial I/O is disabled in Phase 15. Use loopback bench mode; Phase 16 safety gates are required."));
    }

    public Task CloseAsync(CancellationToken cancellationToken = default)
    {
        _port?.Dispose();
        _port = null;
        return Task.CompletedTask;
    }

    public Task WriteAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default) =>
        Task.FromException(new InvalidOperationException("Physical serial writes are hard-disabled until Phase 16."));

    public Task<string?> ReadLineAsync(CancellationToken cancellationToken = default) =>
        Task.FromException<string?>(new InvalidOperationException("Physical serial reads are hard-disabled until Phase 16."));

    public ValueTask DisposeAsync()
    {
        _port?.Dispose();
        _port = null;
        return ValueTask.CompletedTask;
    }
}
