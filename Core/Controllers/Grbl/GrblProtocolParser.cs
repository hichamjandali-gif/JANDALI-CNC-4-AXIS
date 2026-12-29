using System.Globalization;

namespace JandaliCnc4Axis.Core.Controllers.Grbl;

public sealed class GrblProtocolParser
{
    private readonly GrblBoardProfile _profile;

    public GrblProtocolParser(GrblBoardProfile profile)
    {
        _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        var validation = profile.Validate();
        if (!validation.IsSuccess) throw new ArgumentException(validation.Message, nameof(profile));
    }

    public GrblProtocolMessage Parse(string line)
    {
        if (line is null) throw new ArgumentNullException(nameof(line));
        var raw = line.Trim();
        if (raw.Length == 0) return new(GrblMessageKind.Unknown, raw);
        if (raw.Equals("ok", StringComparison.OrdinalIgnoreCase)) return new(GrblMessageKind.Ok, raw);
        if (raw.StartsWith("error:", StringComparison.OrdinalIgnoreCase))
            return new(GrblMessageKind.Error, raw, NumericCode: ParseCode(raw[6..]), Text: raw);
        if (raw.StartsWith("ALARM:", StringComparison.OrdinalIgnoreCase))
            return new(GrblMessageKind.Alarm, raw, NumericCode: ParseCode(raw[6..]), Text: raw);
        if (raw.StartsWith("Grbl ", StringComparison.OrdinalIgnoreCase))
            return new(GrblMessageKind.Startup, raw, Text: raw);
        if (raw.StartsWith("[") && raw.EndsWith("]"))
            return new(GrblMessageKind.Message, raw, Text: raw);
        if (raw.StartsWith("<") && raw.EndsWith(">"))
            return new(GrblMessageKind.Status, raw, ParseStatus(raw));
        return new(GrblMessageKind.Unknown, raw);
    }

    private GrblStatusReport ParseStatus(string raw)
    {
        var fields = raw[1..^1].Split('|');
        var state = fields[0];
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var field in fields.Skip(1))
        {
            var separator = field.IndexOf(':');
            if (separator > 0) values[field[..separator]] = field[(separator + 1)..];
        }

        var machine = ParseAxes(values.GetValueOrDefault("MPos"));
        var work = ParseAxes(values.GetValueOrDefault("WPos"));
        var offset = ParseAxes(values.GetValueOrDefault("WCO"));
        double? feed = null, spindle = null;
        if (values.TryGetValue("FS", out var fs))
        {
            var pair = fs.Split(',');
            if (pair.Length > 0) feed = ParseNumber(pair[0]);
            if (pair.Length > 1) spindle = ParseNumber(pair[1]);
        }
        else if (values.TryGetValue("F", out var f)) feed = ParseNumber(f);

        return new GrblStatusReport(state, machine, work, offset, feed, spindle,
            values.GetValueOrDefault("Pn"), raw);
    }

    private IReadOnlyDictionary<GrblAxis, double>? ParseAxes(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var values = text.Split(',');
        if (values.Length < 3 || values.Length > _profile.SupportedAxes.Count)
            throw new FormatException($"Position field has {values.Length} axes; profile permits {_profile.SupportedAxes.Count}.");
        var result = new Dictionary<GrblAxis, double>();
        for (var i = 0; i < values.Length; i++)
        {
            if (!double.TryParse(values[i], NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
                !double.IsFinite(value))
                throw new FormatException("Position contains an invalid numeric value.");
            result[_profile.SupportedAxes[i]] = value;
        }
        return result;
    }

    private static double? ParseNumber(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value)
            ? value : null;

    private static int? ParseCode(string text) =>
        int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var code) ? code : null;
}
