using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using JandaliCnc4Axis.Core.Projects;

namespace JandaliCnc4Axis.Core.Cam;

public sealed class GCodeGenerationOptions
{
    public bool UseInches { get; init; }
    public bool EnableA { get; init; }
    public double? ExplicitAAngleDegrees { get; init; }
    public bool EnableArcs { get; init; }
    public string WorkCoordinateSystem { get; init; } = "G54";
    public double? SafeZ { get; init; }
    public string ProgramName { get; init; } = "JANDALI";
}

public sealed record GCodeLineMapping(int LineNumber, Guid? OperationId, string? OperationName,
    int? MoveIndex, ToolpathMoveKind? MoveKind);

public sealed record GCodeGenerationResult(string Code, IReadOnlyList<GCodeLineMapping> LineMap,
    IReadOnlyList<string> Errors)
{
    public bool IsValid => Errors.Count == 0 && !string.IsNullOrWhiteSpace(Code);
}

public sealed record GCodeValidationIssue(int LineNumber, string Code, string Message);
public sealed record GCodeValidationResult(IReadOnlyList<GCodeValidationIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>Offline-only deterministic G-code generation. No controller or transport APIs.</summary>
public static class GCodeGenerator
{
    public static GCodeGenerationResult Generate(ProjectDocument? project,
        IReadOnlyList<GeneratedOperationToolpath>? toolpaths,
        ToolpathSimulationResult? verification, GCodeGenerationOptions? options = null)
    {
        options ??= new GCodeGenerationOptions();
        var output = new StringBuilder();
        var map = new List<GCodeLineMapping>();
        if (project is null || toolpaths is null || verification is null)
            return Invalid("Project, toolpaths and Phase 11 verification report are required.");
        if (verification.Verification is null)
            return Invalid("A Phase 11 verification report is mandatory.");
        if (verification.Verification.HasErrors)
            return Invalid("G-code generation blocked: Phase 11 verification contains Error findings.");
        if (!string.Equals(verification.VerifiedProjectFingerprint, ProjectFingerprint.Compute(project), StringComparison.Ordinal))
            return Invalid("G-code generation blocked: the project is not the exact project configuration verified by Phase 11.");
        if (!string.Equals(verification.VerifiedToolpathFingerprint, ToolpathFingerprint.Compute(toolpaths), StringComparison.Ordinal))
            return Invalid("G-code generation blocked: the supplied toolpaths are not the exact toolpaths verified by Phase 11.");
        if (!verification.IsValid)
            return Invalid("G-code generation blocked: toolpath verification is not valid.");
        if (toolpaths.Count == 0 || toolpaths.Any(p => p.Moves.Count == 0))
            return Invalid("At least one non-empty verified toolpath is required.");
        if (options.EnableA != options.ExplicitAAngleDegrees.HasValue)
            return Invalid("A-axis output requires an explicitly enabled axis and an explicit finite angle.");
        if (options.ExplicitAAngleDegrees is double a && !double.IsFinite(a))
            return Invalid("A-axis angle must be finite.");
        if (options.WorkCoordinateSystem is not ("G54" or "G55" or "G56" or "G57" or "G58" or "G59"))
            return Invalid("Work coordinate system must be G54 through G59.");
        if (project.Cam is null || project.Cam.WorkOriginZ is not double originZ ||
            project.Cam.SafeHeight is not double configuredSafe ||
            !double.IsFinite(originZ) || !double.IsFinite(configuredSafe) || configuredSafe <= 0)
            return Invalid("A finite work-origin Z and positive CAM SafeHeight are required.");
        var expectedSafeZ = originZ + configuredSafe;
        var safeZ = options.SafeZ ?? expectedSafeZ;
        if (!double.IsFinite(expectedSafeZ) || !double.IsFinite(safeZ) ||
            Math.Abs(expectedSafeZ - safeZ) > 1e-8)
            return Invalid("Safe Z must equal WorkOriginZ plus the validated CAM SafeHeight.");
        if (options.UseInches != string.Equals(project.Units, "inch", StringComparison.OrdinalIgnoreCase))
            return Invalid("G20/G21 selection must match the project's stored coordinate units.");
        var tools = project.Tools.ToDictionary(t => t.Id);
        var operations = project.Operations.ToDictionary(o => o.Id);
        if (toolpaths.Any(p => !operations.ContainsKey(p.OperationId) ||
            operations[p.OperationId].ToolId is not Guid id || !tools.ContainsKey(id)))
            return Invalid("Every generated path must reference a known operation and tool.");

        var units = options.UseInches ? "G20" : "G21";
        Add($"; {CleanComment(options.ProgramName)}");
        Add("; JANDALI OFFLINE G-CODE — REVIEW BEFORE USE");
        Add(units);
        Add("G17");
        Add("G90");
        Add(options.WorkCoordinateSystem);
        Add("G0 Z" + N(safeZ));
        foreach (var path in toolpaths)
        {
            var operation = operations[path.OperationId];
            var tool = tools[operation.ToolId!.Value];
            Add($"; OPERATION: {CleanComment(operation.Name)} ({CleanComment(operation.Type)})", path, null);
            Add($"; TOOL: {CleanComment(tool.Name)} | MANUAL TOOL SELECTION REQUIRED", path, null);
            if (tool.SpindleSpeedRpm <= 0)
                return Invalid($"Operation '{operation.Name}' has no positive spindle RPM.");
            Add("M5", path, null);
            Add("M3 S" + tool.SpindleSpeedRpm.ToString(CultureInfo.InvariantCulture), path, null);
            ToolpathPosition? previous = null;
            for (var i = 0; i < path.Moves.Count; i++)
            {
                var move = path.Moves[i];
                if (!Finite(move.Position) || !double.IsFinite(move.FeedRate) || move.FeedRate <= 0)
                    return Invalid($"Operation '{operation.Name}' contains an invalid coordinate or feed.");
                if (options.EnableA && (move.Position.A.HasValue &&
                    Math.Abs(move.Position.A.Value - options.ExplicitAAngleDegrees!.Value) > 1e-7))
                    return Invalid("Toolpath A coordinates do not match the explicitly selected indexed A angle.");
                if (!options.EnableA && move.Position.A.HasValue)
                    return Invalid("A-axis coordinate found while A-axis output is disabled.");
                var rapid = move.Kind == ToolpathMoveKind.Rapid;
                var arc = options.EnableArcs && move.ArcCenter is not null;
                if (arc && (rapid || previous is null || move.Kind is ToolpathMoveKind.Retract))
                    return Invalid("Arc metadata is allowed only on a cutting move with a known start point.");
                var words = new StringBuilder(rapid ? "G0" : arc ? (move.ArcClockwise ? "G2" : "G3") : "G1");
                words.Append(" X").Append(N(move.Position.X));
                words.Append(" Y").Append(N(move.Position.Y));
                words.Append(" Z").Append(N(move.Position.Z));
                if (options.EnableA) words.Append(" A").Append(N(options.ExplicitAAngleDegrees!.Value));
                if (!rapid)
                {
                    words.Append(" F").Append(N(move.FeedRate));
                    if (arc)
                    {
                        var center = move.ArcCenter!;
                        words.Append(" I").Append(N(center.X - previous!.X));
                        words.Append(" J").Append(N(center.Y - previous.Y));
                    }
                }
                Add(words.ToString(), path, i, move.Kind);
                previous = move.Position;
            }
            Add("G0 Z" + N(safeZ), path, null);
        }
        Add("M5");
        Add("M30");
        var code = output.ToString();
        var parsed = GCodeValidator.Validate(code, options.EnableA);
        if (!parsed.IsValid)
            return new GCodeGenerationResult(string.Empty, map, parsed.Issues.Select(x =>
                $"Line {x.LineNumber}: {x.Message}").ToArray());
        return new GCodeGenerationResult(code, map, Array.Empty<string>());

        void Add(string line, GeneratedOperationToolpath? path = null, int? moveIndex = null,
            ToolpathMoveKind? kind = null)
        {
            output.AppendLine(line);
            map.Add(new(map.Count + 1, path?.OperationId, path?.OperationName, moveIndex, kind));
        }
        GCodeGenerationResult Invalid(string message) => new(string.Empty, Array.Empty<GCodeLineMapping>(), new[] { message });
    }

    private static string N(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);
    private static bool Finite(ToolpathPosition p) => double.IsFinite(p.X) && double.IsFinite(p.Y) &&
        double.IsFinite(p.Z) && (!p.A.HasValue || double.IsFinite(p.A.Value));
    private static string CleanComment(string? value) => (value ?? string.Empty)
        .Replace("\r", " ").Replace("\n", " ").Replace("(", "[").Replace(")", "]").Trim();
}

/// <summary>Independent strict parser for the deliberately small offline G-code subset.</summary>
public static class GCodeValidator
{
    private static readonly Regex Word = new(@"([A-Z])([+-]?(?:\d+(?:\.\d*)?|\.\d+))",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly HashSet<int> AllowedG = new() { 0, 1, 2, 3, 17, 20, 21, 54, 55, 56, 57, 58, 59, 90 };
    private static readonly HashSet<int> AllowedM = new() { 3, 5, 30 };

    public static GCodeValidationResult Validate(string? code, bool allowA = false)
    {
        var issues = new List<GCodeValidationIssue>();
        if (string.IsNullOrWhiteSpace(code))
            return new(new[] { new GCodeValidationIssue(1, "EMPTY", "G-code is empty.") });
        var feedKnown = false;
        var spindleStarted = false;
        var ended = false;
        var x = 0d; var y = 0d;
        var lines = code.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            var raw = lines[index];
            var line = Regex.Replace(raw, @"\([^)]*\)", string.Empty).Trim();
            if (line.Length == 0 || line.StartsWith(';') || line == "%") continue;
            if (ended) { Issue("AFTER_END", "No commands are allowed after M30."); continue; }
            var matches = Word.Matches(line);
            var residue = Word.Replace(line, string.Empty).Replace(" ", string.Empty).Replace("\t", string.Empty);
            if (residue.Length != 0) { Issue("SYNTAX", "Line contains unsupported or malformed text."); continue; }
            var values = new Dictionary<char, double>();
            var gCodes = new List<int>(); var mCodes = new List<int>();
            foreach (Match match in matches)
            {
                var letter = match.Groups[1].Value[0];
                if (!double.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
                    !double.IsFinite(value)) { Issue("NON_FINITE", "Numeric words must be finite."); continue; }
                if (letter is 'G' or 'M')
                {
                    if (Math.Abs(value - Math.Round(value)) > 1e-8) { Issue("CODE_FORMAT", "G and M codes must be integers."); continue; }
                    if (letter == 'G') gCodes.Add((int)value); else mCodes.Add((int)value);
                }
                else if (letter is 'X' or 'Y' or 'Z' or 'A' or 'I' or 'J' or 'F' or 'S')
                {
                    if (!values.TryAdd(letter, value)) Issue("DUPLICATE_WORD", $"Duplicate {letter} word.");
                }
                else Issue("UNSUPPORTED_WORD", $"Word {letter} is not supported.");
            }
            foreach (var g in gCodes) if (!AllowedG.Contains(g)) Issue("UNSUPPORTED_G", $"G{g} is not supported.");
            foreach (var m in mCodes) if (!AllowedM.Contains(m)) Issue("UNSUPPORTED_M", $"M{m} is not supported.");
            if (!allowA && values.ContainsKey('A')) Issue("A_DISABLED", "A-axis word is forbidden in 3-axis mode.");
            if (values.TryGetValue('F', out var f))
            {
                if (f <= 0) Issue("INVALID_FEED", "Feed rate F must be positive.");
                else feedKnown = true;
            }
            if (values.TryGetValue('S', out var s) && s <= 0) Issue("INVALID_SPINDLE", "Spindle RPM S must be positive.");
            if (mCodes.Contains(3))
            {
                if (!values.ContainsKey('S') || values['S'] <= 0) Issue("SPINDLE_RPM_REQUIRED", "M3 requires a positive S RPM value.");
                else spindleStarted = true;
            }
            if (mCodes.Contains(5)) spindleStarted = false;
            var motion = gCodes.LastOrDefault(g => g is 0 or 1 or 2 or 3, -1);
            if (motion is 1 or 2 or 3 && !feedKnown)
                Issue("FEED_REQUIRED", "A positive F feed must be established before cutting motion.");
            if (motion is 1 or 2 or 3 && !spindleStarted)
                Issue("SPINDLE_REQUIRED", "Spindle must be started before cutting motion.");
            if (motion is 2 or 3)
            {
                if (!values.ContainsKey('I') || !values.ContainsKey('J') ||
                    (!values.ContainsKey('X') && !values.ContainsKey('Y')))
                    Issue("ARC_CENTER_REQUIRED", "G2/G3 requires endpoint X/Y and incremental I/J center offsets.");
                else
                {
                    var sx = x; var sy = y;
                    var ex = values.GetValueOrDefault('X', x); var ey = values.GetValueOrDefault('Y', y);
                    var i = values['I']; var j = values['J'];
                    var r1 = Math.Sqrt(i*i + j*j);
                    var r2 = Math.Sqrt((ex - sx - i)*(ex - sx - i) + (ey - sy - j)*(ey - sy - j));
                    if (r1 <= 1e-8 || Math.Abs(r1-r2) > Math.Max(0.01, r1 * 0.001))
                        Issue("ARC_RADIUS_MISMATCH", "Arc start/end radii do not match the I/J center.");
                }
            }
            if (values.ContainsKey('X')) x = values['X'];
            if (values.ContainsKey('Y')) y = values['Y'];
            if (mCodes.Contains(30)) ended = true;

            void Issue(string codeName, string message) => issues.Add(new(index + 1, codeName, message));
        }
        if (!ended) issues.Add(new(lines.Length, "END_REQUIRED", "Program must terminate with M30."));
        return new(issues);
    }
}
