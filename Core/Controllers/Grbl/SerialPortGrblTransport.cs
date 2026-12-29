using System.IO;
using System.IO.Ports;
using System.Text;

namespace JandaliCnc4Axis.Core.Controllers.Grbl;

/// <summary>
/// SerialPort transport implementation. Physical open/read/write remain hard-disabled
/// in Phase 15 and require the separately reviewed Phase 16 safety authorization.
/// </summary>
public sealed class SerialPortGrblTransport : IGrblTransport
{
    private static readonly bool Phase15PhysicalIoEnabled = false;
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
        if (!Phase15PhysicalIoEnabled)
            return Task.FromResult(ControllerOperationResult.Failure("PHYSICAL_IO_LOCKED",
                "Physical serial I/O is disabled in Phase 15. Use loopback bench mode; Phase 16 safety gates are required."));
        try
        {
            _port = new SerialPort(_portName, _baudRate, Parity.None, 8, StopBits.One)
            {
                Encoding = Encoding.ASCII,
                NewLine = "\n",
                ReadTimeout = 1000,
                WriteTimeout = 1000,
                DtrEnable = false,
                RtsEnable = false
            };
            _port.Open();
            return Task.FromResult(ControllerOperationResult.Success("Serial port opened."));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            _port?.Dispose();
            _port = null;
            return Task.FromResult(ControllerOperationResult.Failure("SERIAL_OPEN_FAILED", ex.Message));
        }
    }

    public Task CloseAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _port?.Dispose();
        _port = null;
        return Task.CompletedTask;
    }

    public async Task WriteAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
    {
        if (!Phase15PhysicalIoEnabled) throw new InvalidOperationException("Physical serial writes are hard-disabled until Phase 16.");
        if (_port?.IsOpen != true) throw new InvalidOperationException("Serial port is not open.");
        await _port.BaseStream.WriteAsync(data, cancellationToken).ConfigureAwait(false);
        await _port.BaseStream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<string?> ReadLineAsync(CancellationToken cancellationToken = default)
    {
        if (!Phase15PhysicalIoEnabled) throw new InvalidOperationException("Physical serial reads are hard-disabled until Phase 16.");
        var port = _port;
        if (port?.IsOpen != true) throw new InvalidOperationException("Serial port is not open.");
        return await Task.Run(() => port.ReadLine(), cancellationToken).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        _port?.Dispose();
        _port = null;
        return ValueTask.CompletedTask;
    }
}
