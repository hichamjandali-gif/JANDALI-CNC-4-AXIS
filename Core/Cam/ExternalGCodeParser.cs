namespace JandaliCnc4Axis.Core.Cam;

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
