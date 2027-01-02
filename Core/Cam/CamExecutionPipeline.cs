namespace JandaliCnc4Axis.Core.Cam;

/// <summary>Fully validated CAM execution payload; it is still simulation-only.</summary>
public sealed record PreparedCamExecution(
    CamExecutionProgram CamProgram,
    MotionPlan MotionPlan,
    ToolpathSimulationResult Verification,
    IReadOnlyList<SimulationFinding> AcknowledgedWarnings);

public sealed record CamExecutionPreparationResult(
    PreparedCamExecution? Prepared,
    IReadOnlyList<string> Errors)
{
    public bool IsValid => Prepared is not null && Errors.Count == 0;
}

/// <summary>
/// Enforces exact project/toolpath verification identity before planning CAM motion.
/// It has no controller or hardware dependencies.
/// </summary>
public static class CamExecutionPipeline
{
    public static CamExecutionPreparationResult Prepare(
        ProjectDocument? project,
        IReadOnlyList<GeneratedOperationToolpath>? toolpaths,
        ToolpathSimulationResult? verification,
        ToolpathPosition? currentMachinePosition,
        MotionPlannerOptions? plannerOptions,
        CamExecutionAdapterOptions? adapterOptions = null,
        bool acknowledgeVerificationWarnings = false)
    {
        var errors = new List<string>();
        if (project is null || toolpaths is null || toolpaths.Count == 0)
            return Fail("A project and generated CAM toolpaths are required.");
        if (verification is null)
            return Fail("CAM verification is required before execution can be prepared.");
        if (verification.Verification.HasErrors)
            return Fail("CAM verification contains errors; execution is blocked.");
        var projectFingerprint = ProjectFingerprint.Compute(project);
        var toolpathFingerprint = ToolpathFingerprint.Compute(toolpaths);
        if (!string.Equals(projectFingerprint, verification.VerifiedProjectFingerprint, StringComparison.Ordinal) ||
            !string.Equals(toolpathFingerprint, verification.VerifiedToolpathFingerprint, StringComparison.Ordinal))
            return Fail("CAM verification fingerprints do not match the current project and ordered toolpaths.");
        if (verification.Verification.HasWarnings && !acknowledgeVerificationWarnings)
            return Fail("CAM verification has warnings; explicit operator acknowledgement is required.");

        var conversion = CamExecutionAdapter.Convert(toolpaths, currentMachinePosition, adapterOptions);
        if (!conversion.IsValid || conversion.ExecutionProgram is null)
            return Fail(conversion.Errors.ToArray());
        if (plannerOptions is null)
            return Fail("Explicit motion planner limits and settings are required.");

        var plan = MotionPlanner.Plan(conversion.ExecutionProgram.Program, plannerOptions);
        if (!plan.IsValid || plan.Blocks.Count != conversion.ExecutionProgram.Program.Moves.Count)
            return Fail(plan.Issues.Select(issue =>
                $"Line {issue.SourceLine?.ToString() ?? "—"} [{issue.Code}]: {issue.Message}").ToArray());
        if (plan.Blocks.Count == 0)
            return Fail("Motion planner produced no executable blocks.");

        return new CamExecutionPreparationResult(
            new PreparedCamExecution(conversion.ExecutionProgram, plan, verification,
                verification.Verification.Findings.Where(x => x.Severity == SimulationSeverity.Warning).ToArray()),
            errors);

        CamExecutionPreparationResult Fail(params string[] messages)
        {
            errors.AddRange(messages.Where(message => !string.IsNullOrWhiteSpace(message)));
            return new CamExecutionPreparationResult(null, errors);
        }
    }
}
