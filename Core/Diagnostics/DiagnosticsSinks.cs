using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace JandaliCnc4Axis.Core.Diagnostics;

public enum DiagnosticLevel { Trace, Information, Warning, Error, Critical }
public sealed record DiagnosticEvent(DateTimeOffset TimestampUtc, DiagnosticLevel Level,
    string Code, string Message, string? CorrelationId = null, IReadOnlyDictionary<string, string>? Data = null);

public interface IDiagnosticsSink
{
    void Write(DiagnosticEvent diagnosticEvent);
}

public sealed class JsonLineDiagnosticsSink : IDiagnosticsSink, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    private readonly object _sync = new();
    private readonly StreamWriter _writer;
    private bool _disposed;

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    public JsonLineDiagnosticsSink(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("A log file path is required.", nameof(filePath));
        var fullPath = Path.GetFullPath(filePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        _writer = new StreamWriter(new FileStream(fullPath, FileMode.Append, FileAccess.Write, FileShare.Read,
            4096, FileOptions.WriteThrough)) { AutoFlush = true };
    }

    public void Write(DiagnosticEvent diagnosticEvent)
    {
        ArgumentNullException.ThrowIfNull(diagnosticEvent);
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _writer.WriteLine(JsonSerializer.Serialize(diagnosticEvent, JsonOptions));
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _writer.Dispose();
            _disposed = true;
        }
    }
}

public sealed class InMemoryDiagnosticsSink : IDiagnosticsSink
{
    private readonly List<DiagnosticEvent> _events = new();
    private readonly object _sync = new();
    public void Write(DiagnosticEvent diagnosticEvent)
    {
        ArgumentNullException.ThrowIfNull(diagnosticEvent);
        lock (_sync) _events.Add(diagnosticEvent);
    }
    public IReadOnlyList<DiagnosticEvent> Snapshot()
    {
        lock (_sync) return _events.ToArray();
    }
}
