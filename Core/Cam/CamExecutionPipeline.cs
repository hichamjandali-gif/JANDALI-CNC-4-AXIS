using JandaliCnc4Axis.Core.Projects;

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
        var camSetup = project.Cam;
        if (camSetup is null || camSetup.WorkOriginZ is not double workOriginZ ||
            camSetup.SafeHeight is not double safeHeight ||
            !double.IsFinite(workOriginZ) || !double.IsFinite(safeHeight) || safeHeight <= 0)
            return Fail("Explicit work-origin Z and positive Safe Z are required for CAM execution.");
        var scaleToMm = string.Equals(project.Units, "inch", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(project.Units, "in", StringComparison.OrdinalIgnoreCase) ? 25.4 :
            string.Equals(project.Units, "mm", StringComparison.OrdinalIgnoreCase) ? 1d : double.NaN;
        if (!double.IsFinite(scaleToMm))
            return Fail("Project units must be explicitly mm or inch before CAM execution.");
        var safeZMm = (workOriginZ + safeHeight) * scaleToMm;
        if (!double.IsFinite(safeZMm))
            return Fail("Configured Safe Z overflows after project-unit conversion.");
        if (currentMachinePosition is null || currentMachinePosition.Z < safeZMm - 1e-8)
            return Fail("Current machine Z must already be at or above the configured Safe Z before CAM execution can be prepared.");
        foreach (var path in toolpaths)
        {
            var firstMove = path.Moves.FirstOrDefault();
            var lastMove = path.Moves.LastOrDefault();
            if (firstMove is null || lastMove is null ||
                firstMove.Kind is not (ToolpathMoveKind.Rapid or ToolpathMoveKind.Retract) ||
                firstMove.Position.Z * scaleToMm < safeZMm - 1e-8 ||
                lastMove.Position.Z * scaleToMm < safeZMm - 1e-8)
                return Fail("Every CAM operation must start and finish with an explicit rapid/retract at or above Safe Z.");
        }

        var effectiveAdapterOptions = (adapterOptions ?? new CamExecutionAdapterOptions()) with
        {
            InputUnits = project.Units
        };
        var conversion = CamExecutionAdapter.Convert(toolpaths, currentMachinePosition, effectiveAdapterOptions);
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
