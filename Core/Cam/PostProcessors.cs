using System.Text.RegularExpressions;
using JandaliCnc4Axis.Core.Projects;

namespace JandaliCnc4Axis.Core.Cam;

/// <summary>Describes a versioned offline text post-processor and its explicit compatibility boundary.</summary>
public sealed record PostProcessorMetadata(
    string Id,
    string DisplayName,
    Version Version,
    string Description,
    IReadOnlyList<string> SupportedFeatures,
    IReadOnlyList<string> UnsupportedCommands,
    IReadOnlyList<string> CompatibilityWarnings);

public sealed record PostProcessorOutput(
    PostProcessorMetadata Metadata,
    string Code,
    IReadOnlyList<GCodeLineMapping> LineMap,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings)
{
    public bool IsValid => Errors.Count == 0 && !string.IsNullOrWhiteSpace(Code);
}

/// <summary>
/// Every processor re-enters the mandatory Phase 11 fingerprint/Error gate through
/// GCodeGenerator and independently validates its final transformed text with GCodeValidator.
/// This interface is offline-only; it intentionally exposes no transport/controller API.
/// </summary>
public interface IPostProcessor
{
    PostProcessorMetadata Metadata { get; }
    PostProcessorOutput Process(ProjectDocument? project,
        IReadOnlyList<GeneratedOperationToolpath>? toolpaths,
        ToolpathSimulationResult? verification,
        GCodeGenerationOptions? options = null);
}

public abstract class ValidatedPostProcessor : IPostProcessor
{
    public abstract PostProcessorMetadata Metadata { get; }
    protected abstract string Transform(string code, GCodeGenerationOptions options);

    public PostProcessorOutput Process(ProjectDocument? project,
        IReadOnlyList<GeneratedOperationToolpath>? toolpaths,
        ToolpathSimulationResult? verification,
        GCodeGenerationOptions? options = null)
    {
        options ??= new GCodeGenerationOptions();
        // This is the non-bypassable Phase 11 project/toolpath SHA-256 + Error gate.
        var generated = GCodeGenerator.Generate(project, toolpaths, verification, options);
        if (!generated.IsValid)
            return new(Metadata, string.Empty, generated.LineMap, generated.Errors, Array.Empty<string>());

        var text = Transform(generated.Code, options);
        // No post-processor may weaken the independent parser gate.
        if (Regex.IsMatch(text, @"\bM0?6\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            return Invalid(generated, "Automatic M6 tool changes are not supported; select tools manually.");
        var validation = GCodeValidator.Validate(text, options.EnableA);
        if (!validation.IsValid)
            return new(Metadata, string.Empty, generated.LineMap,
                validation.Issues.Select(i => $"Line {i.LineNumber}: {i.Message}").ToArray(),
                Array.Empty<string>());
        return new(Metadata, text, generated.LineMap, Array.Empty<string>(), GetWarnings(options, toolpaths));
    }

    protected virtual IReadOnlyList<string> GetWarnings(GCodeGenerationOptions options,
        IReadOnlyList<GeneratedOperationToolpath>? toolpaths) => Array.Empty<string>();

    protected static string ParenthesizeComments(string code) =>
        string.Join(Environment.NewLine, code.Replace("\r\n", "\n").Split('\n').Select(line =>
        {
            var trimmed = line.TrimStart();
            if (!trimmed.StartsWith(';')) return line;
            var comment = trimmed[1..].Trim().Replace("(", "[").Replace(")", "]");
            return $"({comment})";
        }));

    private PostProcessorOutput Invalid(GCodeGenerationResult generated, string error) =>
        new(Metadata, string.Empty, generated.LineMap, new[] { error }, Array.Empty<string>());
}

/// <summary>
/// GenericSafe v1.0 emits only the conservative Phase 12 command subset. It does not
/// claim vendor-specific dialect compatibility; unsupported canned cycles, probing,
/// tool changer commands, macros and controller I/O are deliberately absent.
/// </summary>
public sealed class GenericSafePostProcessor : ValidatedPostProcessor
{
    public override PostProcessorMetadata Metadata { get; } = new(
        "generic-safe", "Generic Safe", new Version(1, 0),
        "Conservative ISO-style subset; review and validate on the target control.",
        new[] { "G0/G1", "G2/G3 with I/J", "G17/G20/G21/G90", "G54-G59", "M3/M5/M30", "Manual tool comments" },
        new[] { "M6 automatic tool change", "Canned cycles", "Macros", "Probing", "Controller I/O" },
        new[] { "Not a guarantee of compatibility with every controller." });

    protected override string Transform(string code, GCodeGenerationOptions options) => code;
}

/// <summary>
/// GRBL v1.0 uses parenthesized comments and the conservative GRBL-compatible motion
/// subset. No M6, canned cycles, macros, probing, tool-length offsets or controller
/// commands are emitted. A is not part of standard 3-axis GRBL; indexed A is opt-in only.
/// </summary>
public sealed class GrblPostProcessor : ValidatedPostProcessor
{
    public override PostProcessorMetadata Metadata { get; } = new(
        "grbl", "GRBL", new Version(1, 0),
        "GRBL 1.1-style 3-axis baseline. Indexed A output is an explicit non-standard extension and needs a compatible fork/configuration.",
        new[] { "G0/G1", "G2/G3 I/J", "G17/G20/G21/G90", "G54-G59", "M3/M5/M30", "Parenthesized comments" },
        new[] { "M6", "Canned cycles", "Macros", "Probing", "Tool length compensation", "Controller I/O" },
        new[] { "Standard GRBL is 3-axis; A output is not standard GRBL and requires explicit opt-in plus compatible firmware." });

    protected override string Transform(string code, GCodeGenerationOptions options) => ParenthesizeComments(code);

    protected override IReadOnlyList<string> GetWarnings(GCodeGenerationOptions options,
        IReadOnlyList<GeneratedOperationToolpath>? toolpaths) =>
        options.EnableA
            ? new[] { "A-axis words are non-standard for ordinary 3-axis GRBL. Use only a verified rotary-capable GRBL fork and matching configuration." }
            : Array.Empty<string>();
}

/// <summary>
/// Mach3 v1.0 uses parenthesized operator comments and the supported modal/motion subset.
/// Indexed X/Y/Z/A is supported only when A was explicitly enabled and verified. Tool
/// changes are operator-managed comments; M6 automation, macros and Mach3-specific I/O
/// are intentionally not generated by this offline baseline.
/// </summary>
public sealed class Mach3PostProcessor : ValidatedPostProcessor
{
    public override PostProcessorMetadata Metadata { get; } = new(
        "mach3", "Mach3", new Version(1, 0),
        "Mach3-oriented text layout using parenthesized comments and explicit program end.",
        new[] { "G0/G1", "G2/G3 I/J", "G17/G20/G21/G90", "G54-G59", "M3/M5/M30", "Indexed A when explicitly enabled", "Manual tool comments" },
        new[] { "Automatic M6 tool change", "Mach3 macros", "OEM relay/I/O commands", "Probing cycles", "ATC automation" },
        new[] { "Confirm motor tuning, axis mapping, offsets and dialect settings in the target Mach3 profile before any future machine use." });

    protected override string Transform(string code, GCodeGenerationOptions options)
    {
        var lines = ParenthesizeComments(code).Replace("\r\n", "\n").Split('\n');
        if (lines.Length > 0) lines[0] = "(JANDALI MACH3 POST PROCESSOR v1.0)";
        if (lines.Length > 1) lines[1] = "(OFFLINE OUTPUT - REVIEW BEFORE USE)";
        return string.Join(Environment.NewLine, lines);
    }
}

public static class PostProcessorCatalog
{
    private static readonly IPostProcessor[] Items =
    {
        new GenericSafePostProcessor(),
        new GrblPostProcessor(),
        new Mach3PostProcessor()
    };

    public static IReadOnlyList<IPostProcessor> All => Items;
    public static IPostProcessor Get(string? id) =>
        Items.FirstOrDefault(p => string.Equals(p.Metadata.Id, id, StringComparison.OrdinalIgnoreCase))
        ?? Items[0];
}
