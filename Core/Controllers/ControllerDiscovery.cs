using System.IO;
using System.IO.Ports;
using Microsoft.Win32;
using System.Text.RegularExpressions;

namespace JandaliCnc4Axis.Core.Controllers;

public sealed record ControllerDiscoveryResult(
    IReadOnlyList<string> ComPorts,
    IReadOnlyList<string> RegisteredUsbIds);

/// <summary>
/// Read-only discovery. It never opens a serial port, loads a vendor driver,
/// performs a firmware handshake, or sends motion/control commands.
/// Registry USB entries are informational and may be stale.
/// </summary>
public static class ControllerDiscovery
{
    private static readonly Regex UsbIdPattern = new(@"VID_([0-9A-F]{4})&PID_([0-9A-F]{4})",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static ControllerDiscoveryResult ScanReadOnly()
    {
        string[] ports;
        try { ports = SerialPort.GetPortNames().OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        { ports = Array.Empty<string>(); }

        var ids = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var usb = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB", writable: false);
            if (usb is not null)
            {
                foreach (var deviceKeyName in usb.GetSubKeyNames())
                {
                    var match = UsbIdPattern.Match(deviceKeyName);
                    if (!match.Success) continue;
                    using var deviceKey = usb.OpenSubKey(deviceKeyName, writable: false);
                    if (deviceKey is null) continue;
                    foreach (var instanceName in deviceKey.GetSubKeyNames())
                    {
                        using var instance = deviceKey.OpenSubKey(instanceName, writable: false);
                        if (instance is not null)
                            ids.Add($"VID_{match.Groups[1].Value.ToUpperInvariant()}&PID_{match.Groups[2].Value.ToUpperInvariant()}");
                    }
                }
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            // Discovery is best-effort and remains read-only.
        }

        return new ControllerDiscoveryResult(ports, ids.ToArray());
    }
}