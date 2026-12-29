using System.Globalization;
using System.Text.RegularExpressions;

namespace JandaliCnc4Axis.Core.Cam;

public sealed record ExternalGCodeIssue(int LineNumber, string Code, string Message);
public sealed record ExternalGCodeLine(int LineNumber, string Text, int? MoveIndex);
public sealed record ExternalGCodeMove(int SourceLine, ToolpathMoveKind Kind,
    ToolpathPosition Start, ToolpathPosition End, double FeedRate, double? SpindleRpm, bool SpindleOn,
    int MotionCode);

public sealed record ExternalGCodeProgram(
    string SourceName,
    IReadOnlyList<ExternalGCodeLine> Lines,
    IReadOnlyList<ExternalGCodeMove> Moves,
    IReadOnlyList<ExternalGCodeIssue> Errors,
    IReadOnlyList<string> Warnings,
    bool UsesInches)
{
    public bool IsValid => Errors.Count == 0 && Moves.Count > 0;
}

/// <summary>
/// Tolerant offline importer for common ISO-style CAM output. It normalizes whitespace,
/// sequence numbers, checksums and comments, but rejects commands whose machine semantics
/// cannot be safely represented by this preview. It never sends commands to hardware.
/// </summary>
public static class ExternalGCodeParser
{
    private static readonly Regex Word = new(@"([A-Z])([+-]?(?:\d+(?:\.\d*)?|\.\d+))",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private const double Epsilon = 1e-8;

    public static ExternalGCodeProgram Parse(string? code, string sourceName = "External program",
        double maximumArcStepDegrees = 5)
    {
        var errors = new List<ExternalGCodeIssue>();
        var warnings = new HashSet<string>(StringComparer.Ordinal);
        var lines = new List<ExternalGCodeLine>();
        var moves = new List<ExternalGCodeMove>();
        if (string.IsNullOrWhiteSpace(code))
            return new(sourceName, lines, moves,
                new[] { new ExternalGCodeIssue(1, "EMPTY", "G-code file is empty.") },
                Array.Empty<string>(), false);
        if (!double.IsFinite(maximumArcStepDegrees) || maximumArcStepDegrees <= 0 || maximumArcStepDegrees > 45)
            throw new ArgumentOutOfRangeException(nameof(maximumArcStepDegrees));

        var position = new ToolpathPosition(0, 0, 0);
        var absolute = true;
        var absoluteArcCenter = false;
        var inches = false;
        var plane = 17;
        var motion = 0;
        var feed = 0d;
        double? spindle = null;
        var spindleOn = false;
        var ended = false;
        var sourceLines = code.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

        for (var index = 0; index < sourceLines.Length; index++)
        {
            var raw = sourceLines[index];
            var lineNumber = index + 1;
            if (!HasBalancedParentheses(raw))
            {
                AddError(lineNumber, "COMMENT_UNBALANCED", "Parenthesis comments must be balanced on each source line.");
                lines.Add(new(lineNumber, raw, null));
                continue;
            }
            var clean = StripComments(raw);
            var trimmed = clean.Trim();
            if (trimmed.Length == 0 || trimmed == "%") { lines.Add(new(lineNumber, raw, null)); continue; }
            if (trimmed.StartsWith('/')) trimmed = trimmed[1..].TrimStart();
            var checksum = trimmed.IndexOf('*');
            if (checksum >= 0) trimmed = trimmed[..checksum];
            if (ended)
            {
                if (trimmed.Length > 0) AddError(lineNumber, "AFTER_END", "Commands after M2/M30 are ignored and are not accepted.");
                lines.Add(new(lineNumber, raw, null));
                continue;
            }

            var matches = Word.Matches(trimmed);
            var residue = Word.Replace(trimmed, string.Empty).Replace(" ", string.Empty).Replace("\t", string.Empty);
            if (residue.Length != 0)
            {
                AddError(lineNumber, "SYNTAX", $"Unsupported or malformed text '{residue}'.");
                lines.Add(new(lineNumber, raw, null));
                continue;
            }

            var values = new Dictionary<char, double>();
            var gCodes = new List<double>();
            var mCodes = new List<int>();
            foreach (Match match in matches)
            {
                var letter = char.ToUpperInvariant(match.Groups[1].Value[0]);
                if (!double.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
                    !double.IsFinite(value))
                {
                    AddError(lineNumber, "NON_FINITE", $"Word {letter} must contain a finite number.");
                    continue;
                }
                if (letter is 'N' or 'O') continue;
                if (letter == 'G') { gCodes.Add(value); continue; }
                if (letter == 'M')
                {
                    if (Math.Abs(value - Math.Round(value)) > Epsilon) AddError(lineNumber, "M_FORMAT", "M codes must be integers.");
                    else mCodes.Add((int)value);
                    continue;
                }
                if (letter is 'X' or 'Y' or 'Z' or 'I' or 'J' or 'K' or 'R' or 'F' or 'S' or 'A' or 'T' or 'H')
                {
                    if (!values.TryAdd(letter, value)) AddError(lineNumber, "DUPLICATE_WORD", $"Duplicate {letter} word.");
                    continue;
                }
                AddError(lineNumber, "UNSUPPORTED_WORD", $"Word {letter} is not supported by the external preview parser.");
            }

            // Reject contradictory modal words in a single block instead of silently
            // letting source order decide how the preview interprets the machine state.
            var modalGroups = new (string Name, double[] Codes)[]
            {
                ("motion", new[] { 0d, 1d, 2d, 3d }),
                ("plane", new[] { 17d, 18d, 19d }),
                ("units", new[] { 20d, 21d }),
                ("distance", new[] { 90d, 91d }),
                ("arc-center-distance", new[] { 90.1d, 91.1d }),
                ("feed-rate-mode", new[] { 93d, 94d, 95d }),
                ("path-control", new[] { 61d, 64d }),
                ("work-coordinate-system", Enumerable.Range(54, 6).Select(value => (double)value).ToArray()),
                ("cutter-compensation", new[] { 40d, 41d, 42d }),
                ("tool-length-compensation", new[] { 43d, 49d })
            };
            foreach (var group in modalGroups)
            {
                var selected = new List<double>();
                foreach (var g in gCodes.Where(value => group.Codes.Any(code => Near(value, code))))
                {
                    if (!selected.Any(value => Near(value, g))) selected.Add(g);
                }
                if (selected.Count > 1)
                    AddError(lineNumber, "MODAL_CONFLICT",
                        $"Conflicting G codes in the same {group.Name} modal group: {string.Join(", ", selected.Select(value => $"G{value.ToString("0.###", CultureInfo.InvariantCulture)}"))}.");
            }

            var spindleModes = mCodes.Where(value => value is 3 or 4 or 5).Distinct().ToArray();
            if (spindleModes.Length > 1)
                AddError(lineNumber, "M_MODAL_CONFLICT",
                    $"Conflicting spindle M codes in one block: {string.Join(", ", spindleModes.Select(value => $"M{value}"))}.");

            foreach (var g in gCodes)
            {
                if (Near(g, 0)) motion = 0;
                else if (Near(g, 1)) motion = 1;
                else if (Near(g, 2)) motion = 2;
                else if (Near(g, 3)) motion = 3;
                else if (Near(g, 17)) plane = 17;
                else if (Near(g, 18) || Near(g, 19))
                    AddError(lineNumber, "PLANE_UNSUPPORTED", "Only G17 (XY) arcs are currently supported; G18/G19 are rejected.");
                else if (Near(g, 20)) inches = true;
                else if (Near(g, 21)) inches = false;
                else if (Near(g, 90)) absolute = true;
                else if (Near(g, 91)) absolute = false;
                else if (Near(g, 90.1)) absoluteArcCenter = true;
                else if (Near(g, 91.1)) absoluteArcCenter = false;
                else if (Near(g, 94) || Near(g, 61) || Near(g, 64) ||
                         Enumerable.Range(54, 6).Any(n => Near(g, n)) || Near(g, 40) || Near(g, 43) || Near(g, 49))
                    warnings.Add($"G{g.ToString("0.###", CultureInfo.InvariantCulture)} is accepted as modal metadata only; work offsets/compensation are not applied in this preview.");
                else
                    AddError(lineNumber, "UNSUPPORTED_G", $"G{g.ToString("0.###", CultureInfo.InvariantCulture)} is not supported; its semantics are not guessed.");
            }

            if (values.TryGetValue('A', out var a) && Math.Abs(a) > Epsilon)
                AddError(lineNumber, "A_AXIS_UNSUPPORTED", "Non-zero A-axis motion is excluded from this preview.");
            if (values.ContainsKey('A')) warnings.Add("A-axis words are not rendered; this preview is XYZ only.");

            if (values.TryGetValue('F', out var newFeed))
            {
                if (newFeed <= 0) AddError(lineNumber, "INVALID_FEED", "Feed F must be positive.");
                else feed = newFeed * (inches ? 25.4 : 1);
            }
            if (values.TryGetValue('S', out var newSpindle))
            {
                if (newSpindle < 0) AddError(lineNumber, "INVALID_SPINDLE", "Spindle speed S cannot be negative.");
                else spindle = newSpindle;
            }
            if (values.ContainsKey('T')) warnings.Add("Tool number T is displayed as source text only; automatic tool changes are not executed.");
            foreach (var m in mCodes)
            {
                if (m is 3 or 4) spindleOn = true;
                else if (m == 5) spindleOn = false;
                else if (m is 7 or 8 or 9) warnings.Add("Coolant M-codes are retained as source text only; no coolant output exists.");
                else if (m is 0 or 1) warnings.Add("Program pause M-code is retained as source text only in offline preview.");
                else if (m == 6) warnings.Add("M6 tool change is not executed; tool selection remains an operator-managed manual action.");
                else if (m is 2 or 30) ended = true;
                else AddError(lineNumber, "UNSUPPORTED_M", $"M{m} is not supported by the offline preview parser.");
            }
            if (gCodes.Any(g => Near(g, 80))) AddError(lineNumber, "CANNED_CYCLE_UNSUPPORTED", "Canned cycles are not supported; expand them to explicit XYZ moves in the CAM post-processor.");
            if (errors.Any(e => e.LineNumber == lineNumber))
            {
                lines.Add(new(lineNumber, raw, null));
                continue;
            }

            var start = position;
            var scale = inches ? 25.4 : 1;
            var x = values.TryGetValue('X', out var xv) ? (absolute ? xv * scale : position.X + xv * scale) : position.X;
            var y = values.TryGetValue('Y', out var yv) ? (absolute ? yv * scale : position.Y + yv * scale) : position.Y;
            var z = values.TryGetValue('Z', out var zv) ? (absolute ? zv * scale : position.Z + zv * scale) : position.Z;
            if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z))
            {
                AddError(lineNumber, "COORDINATE_OVERFLOW", "Converted XYZ coordinates exceed the supported numeric range.");
                lines.Add(new(lineNumber, raw, null));
                continue;
            }
            if (values.TryGetValue('K', out var k) && Math.Abs(k) > Epsilon)
            {
                AddError(lineNumber, "ARC_AXIS_UNSUPPORTED", "K offsets are not used in G17 XY arc preview.");
                lines.Add(new(lineNumber, raw, null));
                continue;
            }
            var end = new ToolpathPosition(x, y, z);
            int? lineMoveIndex = null;

            if (motion is 0 or 1 or 2 or 3 && (values.ContainsKey('X') || values.ContainsKey('Y') || values.ContainsKey('Z') ||
                                               (motion is 2 or 3 && (values.ContainsKey('I') || values.ContainsKey('J') || values.ContainsKey('R')))))
            {
                if (motion is 2 or 3)
                {
                    if (plane != 17) AddError(lineNumber, "PLANE_UNSUPPORTED", "Arc interpolation requires G17 XY plane.");
                    else
                    {
                        var arcPoints = BuildArc(start, end, values, inches, absoluteArcCenter, motion == 2, maximumArcStepDegrees, lineNumber);
                        if (arcPoints is null) { AddError(lineNumber, "ARC_INVALID", "Arc geometry is invalid or its radius/center is inconsistent."); lines.Add(new(lineNumber, raw, null)); continue; }
                        lineMoveIndex = moves.Count;
                        var previous = start;
                        foreach (var point in arcPoints)
                        {
                            moves.Add(new(lineNumber, ToolpathMoveKind.Cutting, previous, point, feed, spindle, spindleOn, motion));
                            previous = point;
                        }
                    }
                }
                else
                {
                    lineMoveIndex = moves.Count;
                    moves.Add(new(lineNumber, motion == 0 ? ToolpathMoveKind.Rapid : ToolpathMoveKind.Cutting,
                        start, end, feed, spindle, spindleOn, motion));
                }
                position = end;
                if (motion is 1 or 2 or 3 && feed <= 0)
                    warnings.Add($"Line {lineNumber}: cutting feed is not defined; preview distance is shown but time estimate is unavailable.");
                if (motion is 1 or 2 or 3 && !spindleOn)
                    warnings.Add($"Line {lineNumber}: cutting motion appears while spindle state is off; preview only, no spindle command is issued.");
            }
            lines.Add(new(lineNumber, raw, lineMoveIndex));
        }

        if (moves.Count == 0 && errors.Count == 0)
            AddError(1, "NO_MOTION", "No supported XYZ motion was found in the file.");
        if (!ended) warnings.Add("No M2/M30 program-end code was found; end-of-file was used for preview.");
        if (warnings.Count > 0) warnings.Add("External G-code is previewed only. Work offsets, tool-length offsets, cutter compensation, macros, probing, canned cycles and controller-specific I/O are not executed.");
        return new(sourceName, lines, moves, errors, warnings.ToArray(), inches);

        void AddError(int line, string codeName, string message) => errors.Add(new(line, codeName, message));
    }

    private static List<ToolpathPosition>? BuildArc(ToolpathPosition start, ToolpathPosition end,
        IReadOnlyDictionary<char, double> words, bool inches, bool absoluteCenter, bool clockwise,
        double maxStepDegrees, int lineNumber)
    {
        var scale = inches ? 25.4 : 1;
        double cx, cy;
        if (words.TryGetValue('R', out var radiusWord))
        {
            var radius = Math.Abs(radiusWord * scale);
            var dx = end.X - start.X; var dy = end.Y - start.Y;
            var chord = Math.Sqrt(dx * dx + dy * dy);
            if (radius <= Epsilon || chord <= Epsilon || chord > 2 * radius + 1e-5)
                return null;
            var midX = (start.X + end.X) / 2; var midY = (start.Y + end.Y) / 2;
            var height = Math.Sqrt(Math.Max(0, radius * radius - chord * chord / 4));
            var perpendicularX = -dy / chord; var perpendicularY = dx / chord;
            var candidates = new[]
            {
                (X: midX + perpendicularX * height, Y: midY + perpendicularY * height),
                (X: midX - perpendicularX * height, Y: midY - perpendicularY * height)
            };
            var selected = candidates.Select(candidate => (candidate.X, candidate.Y,
                Sweep: Sweep(start, end, candidate.X, candidate.Y, clockwise)))
                .Where(candidate => radiusWord >= 0 ? Math.Abs(candidate.Sweep) <= Math.PI + 1e-6 :
                    Math.Abs(candidate.Sweep) >= Math.PI - 1e-6)
                .OrderBy(candidate => Math.Abs(candidate.Sweep)).FirstOrDefault();
            cx = selected.X; cy = selected.Y;
        }
        else
        {
            if (!words.ContainsKey('I') && !words.ContainsKey('J'))
                return null;
            var i = words.GetValueOrDefault('I') * scale;
            var j = words.GetValueOrDefault('J') * scale;
            cx = absoluteCenter ? (words.ContainsKey('I') ? i : start.X) : start.X + i;
            cy = absoluteCenter ? (words.ContainsKey('J') ? j : start.Y) : start.Y + j;
        }

        var rStart = Math.Sqrt(Math.Pow(start.X - cx, 2) + Math.Pow(start.Y - cy, 2));
        var rEnd = Math.Sqrt(Math.Pow(end.X - cx, 2) + Math.Pow(end.Y - cy, 2));
        if (rStart <= Epsilon || Math.Abs(rStart - rEnd) > Math.Max(0.02, rStart * 0.002))
            return null;
        var sweep = Sweep(start, end, cx, cy, clockwise);
        var segments = Math.Clamp((int)Math.Ceiling(Math.Abs(sweep) * 180 / Math.PI / maxStepDegrees), 1, 20000);
        var startAngle = Math.Atan2(start.Y - cy, start.X - cx);
        var points = new List<ToolpathPosition>(segments);
        for (var i = 1; i <= segments; i++)
        {
            var t = (double)i / segments;
            var angle = startAngle + sweep * t;
            points.Add(new ToolpathPosition(cx + rStart * Math.Cos(angle),
                cy + rStart * Math.Sin(angle), start.Z + (end.Z - start.Z) * t));
        }
        points[^1] = end;
        return points;
    }

    private static double Sweep(ToolpathPosition start, ToolpathPosition end, double cx, double cy, bool clockwise)
    {
        var a0 = Math.Atan2(start.Y - cy, start.X - cx);
        var a1 = Math.Atan2(end.Y - cy, end.X - cx);
        var sweep = a1 - a0;
        if (clockwise && sweep >= 0) sweep -= 2 * Math.PI;
        if (!clockwise && sweep <= 0) sweep += 2 * Math.PI;
        if (Math.Abs(start.X - end.X) < 1e-7 && Math.Abs(start.Y - end.Y) < 1e-7)
            sweep = clockwise ? -2 * Math.PI : 2 * Math.PI;
        return sweep;
    }

    private static bool HasBalancedParentheses(string line)
    {
        var depth = 0;
        foreach (var character in line)
        {
            if (character == ';' && depth == 0) break;
            if (character == '(') depth++;
            else if (character == ')')
            {
                if (depth == 0) return false;
                depth--;
            }
        }
        return depth == 0;
    }

    private static string StripComments(string line)
    {
        var builder = new System.Text.StringBuilder(line.Length);
        var depth = 0;
        foreach (var character in line)
        {
            if (character == ';' && depth == 0) break;
            if (character == '(') { depth++; continue; }
            if (character == ')' && depth > 0) { depth--; continue; }
            if (depth == 0) builder.Append(character);
        }
        return builder.ToString();
    }

    private static bool Near(double a, double b) => Math.Abs(a - b) < Epsilon;
}
