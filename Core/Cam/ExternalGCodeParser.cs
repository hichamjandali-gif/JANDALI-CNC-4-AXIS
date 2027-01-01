namespace JandaliCnc4Axis.Core.Cam;

public sealed record ExternalGCodeIssue(int LineNumber, string Code, string Message);
public sealed record ExternalGCodeLine(int LineNumber, string Text, int? MoveIndex, int? ProgramStopCode = null, bool IsExecutableBlock = false, IReadOnlyList<int>? MCodes = null, double? SpindleRpm = null, bool SpindleOn = false);
public sealed record ExternalGCodeMove(int SourceLine, ToolpathMoveKind Kind,
    ToolpathPosition Start, ToolpathPosition End, double FeedRate, double? SpindleRpm, bool SpindleOn,
    int MotionCode);
public sealed record ExternalGCodeProgram(
    string SourceName,
    IReadOnlyList<ExternalGCodeLine> Lines,
    IReadOnlyList<ExternalGCodeMove> Moves,
    IReadOnlyList<ExternalGCodeIssue> Errors,
    IReadOnlyList<string> Warnings,
    bool UsesInches,
    bool AllowModalOnly = false)
{
    public bool IsValid => Errors.Count == 0 &&
        (Moves.Count > 0 || (AllowModalOnly && Lines.Any(line => line.IsExecutableBlock)));
}

/// <summary>
/// Compatibility facade retained for existing UI callers. All parsing is delegated to the
/// unified modal interpreter; no second independent parser remains in the external preview path.
/// Coordinates returned in Program.Moves are transformed machine-space millimetres.
/// </summary>
public static class ExternalGCodeParser
{
    public static ExternalGCodeProgram Parse(string? code, string sourceName = "External program",
        double maximumArcStepDegrees = 5) =>
        UnifiedGCodeInterpreter.Interpret(code, sourceName,
            new UnifiedGCodeOptions { MaximumArcStepDegrees = maximumArcStepDegrees }).Program;

    public static UnifiedGCodeResult Interpret(string? code, string sourceName = "External program",
        UnifiedGCodeOptions? options = null) =>
        UnifiedGCodeInterpreter.Interpret(code, sourceName, options);
}
