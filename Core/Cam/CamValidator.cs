using JandaliCnc4Axis.Core.Projects;

namespace JandaliCnc4Axis.Core.Cam;

/// <summary>
/// Deterministic CAM data validation only. This class does not generate toolpaths or machine commands.
/// All stock, datum and safety heights must be explicitly supplied by the operator.
/// </summary>
public static class CamValidator
{
    public static CamValidationResult Validate(ProjectDocument? project)
    {
        var errors = new List<string>();
        if (project is null)
            return new CamValidationResult(new[] { "Project is required." });

        var hasEnabledOperations = project.Operations?.Any(operation => operation is not null && operation.Enabled) == true;
        if (!hasEnabledOperations && project.Cam is null && project.Stock is null && (project.Tools is null || project.Tools.Count == 0))
            return new CamValidationResult(errors);

        if (project.Stock is null)
        {
            if (hasEnabledOperations)
                errors.Add("Stock/material must be explicitly defined before CAM operations can be validated.");
        }
        else
        {
            if (hasEnabledOperations)
            {
                RequirePositive(project.Stock.Length, "Stock length", errors);
                RequirePositive(project.Stock.Width, "Stock width", errors);
                RequirePositive(project.Stock.Height, "Stock height", errors);
                if (string.IsNullOrWhiteSpace(project.Stock.Material))
                    errors.Add("Stock material must be explicitly selected or entered.");
            }
        }

        if (project.Cam is null)
        {
            if (hasEnabledOperations)
                errors.Add("Work origin and safe heights must be explicitly configured.");
        }
        else
        {
            if (hasEnabledOperations)
            {
                RequireFinite(project.Cam.WorkOriginX, "Work origin X", errors);
                RequireFinite(project.Cam.WorkOriginY, "Work origin Y", errors);
                RequireFinite(project.Cam.WorkOriginZ, "Work origin Z", errors);
                RequirePositive(project.Cam.ClearanceHeight, "Clearance height", errors);
                RequirePositive(project.Cam.SafeHeight, "Safe height", errors);
            }
            else
            {
                ValidateOptionalFinite(project.Cam.WorkOriginX, "Work origin X", errors);
                ValidateOptionalFinite(project.Cam.WorkOriginY, "Work origin Y", errors);
                ValidateOptionalFinite(project.Cam.WorkOriginZ, "Work origin Z", errors);
                ValidateOptionalPositive(project.Cam.ClearanceHeight, "Clearance height", errors);
                ValidateOptionalPositive(project.Cam.SafeHeight, "Safe height", errors);
            }
            if (project.Cam.ClearanceHeight is double clearance &&
                project.Cam.SafeHeight is double safe && safe <= clearance)
                errors.Add("Safe height must be greater than clearance height.");
        }

        if (hasEnabledOperations && (project.Tools is null || project.Tools.Count == 0))
            errors.Add("At least one validated cutting tool is required for CAM operations.");

        if (project.Tools is not null)
        {
            foreach (var tool in project.Tools)
            {
                if (tool is null) continue;
                if (!double.IsFinite(tool.Diameter) || tool.Diameter <= 0)
                    errors.Add($"Tool '{tool.Name}' diameter must be finite and greater than zero.");
                if (hasEnabledOperations || tool.FeedRate != 0)
                    RequirePositive(tool.FeedRate, $"Tool '{tool.Name}' feed rate", errors);
                if (hasEnabledOperations || tool.PlungeRate != 0)
                    RequirePositive(tool.PlungeRate, $"Tool '{tool.Name}' plunge rate", errors);
                if (hasEnabledOperations || tool.SpindleSpeedRpm != 0)
                {
                    if (tool.SpindleSpeedRpm <= 0 || tool.SpindleSpeedRpm > 60000)
                        errors.Add($"Tool '{tool.Name}' spindle speed must be between 1 and 60000 RPM.");
                }
                if (hasEnabledOperations || tool.MaxStepDown != 0)
                    RequirePositive(tool.MaxStepDown, $"Tool '{tool.Name}' maximum step-down", errors);
                var toolNeedsStepOver = project.Operations?.Any(operation => operation is not null && operation.Enabled &&
                    operation.ToolId == tool.Id && Enum.TryParse<CamOperationType>(operation.Type, true, out var operationType) &&
                    operationType is CamOperationType.Profile or CamOperationType.Pocket or CamOperationType.Facing) == true;
                if (toolNeedsStepOver || tool.MaxStepOver != 0)
                {
                    if (!double.IsFinite(tool.MaxStepOver) || tool.MaxStepOver <= 0 ||
                        (double.IsFinite(tool.Diameter) && tool.Diameter > 0 && tool.MaxStepOver > tool.Diameter))
                        errors.Add($"Tool '{tool.Name}' maximum step-over must be positive and no greater than tool diameter.");
                }
                if (!double.IsFinite(tool.CornerRadius) || tool.CornerRadius < 0 ||
                    (double.IsFinite(tool.Diameter) && tool.CornerRadius * 2 > tool.Diameter))
                    errors.Add($"Tool '{tool.Name}' corner radius must be zero or no greater than half its diameter.");
                if (!double.IsFinite(tool.TipAngleDegrees) || tool.TipAngleDegrees < 0 || tool.TipAngleDegrees > 180)
                    errors.Add($"Tool '{tool.Name}' tip angle must be between 0 and 180 degrees.");
                if (tool.Flutes < 1 || tool.Flutes > 16)
                    errors.Add($"Tool '{tool.Name}' flute count must be between 1 and 16.");
                if (hasEnabledOperations)
                    RequirePositive(tool.CuttingLength, $"Tool '{tool.Name}' cutting length", errors);
                else if (tool.CuttingLength is double cuttingLength && (!double.IsFinite(cuttingLength) || cuttingLength <= 0))
                    errors.Add($"Tool '{tool.Name}' cutting length must be finite and greater than zero.");
                if (tool.CuttingLength is double fluteLength && double.IsFinite(fluteLength) &&
                    double.IsFinite(tool.MaxStepDown) && tool.MaxStepDown > fluteLength)
                    errors.Add($"Tool '{tool.Name}' maximum step-down cannot exceed its cutting length.");
                if (string.Equals(tool.Type, "Drill", StringComparison.OrdinalIgnoreCase) && tool.TipAngleDegrees <= 0)
                    errors.Add($"Drill '{tool.Name}' must have an explicit positive tip angle.");
            }
        }

        if (project.Operations is null)
        {
            errors.Add("CAM operations collection is required.");
        }
        else
        {
            var toolMap = project.Tools?.Where(tool => tool is not null).GroupBy(tool => tool.Id)
                .ToDictionary(group => group.Key, group => group.First())
                ?? new Dictionary<Guid, ProjectTool>();
            var orders = project.Operations.Where(operation => operation is not null && operation.Enabled)
                .Select(operation => operation.Order).ToArray();
            if (orders.Distinct().Count() != orders.Length)
                errors.Add("Enabled CAM operation order values must be unique.");

            foreach (var operation in project.Operations)
            {
                if (operation is null || !operation.Enabled) continue;
                if (!Enum.TryParse<CamOperationType>(operation.Type, ignoreCase: true, out var type) ||
                    !Enum.IsDefined(type))
                {
                    errors.Add($"Operation '{operation.Name}' has unsupported type '{operation.Type}'.");
                    continue;
                }
                if (operation.Order < 1)
                    errors.Add($"Operation '{operation.Name}' order must be a positive integer.");
                if (operation.ToolId is not Guid toolId || !toolMap.TryGetValue(toolId, out var tool))
                {
                    errors.Add($"Operation '{operation.Name}' must reference an existing cutting tool.");
                    continue;
                }
                RequirePositive(operation.Depth, $"Operation '{operation.Name}' depth", errors);
                RequirePositive(operation.StepDown, $"Operation '{operation.Name}' step-down", errors);
                if (operation.Depth is double depth && double.IsFinite(depth) &&
                    project.Stock?.Height is double stockHeight && double.IsFinite(stockHeight) && depth > stockHeight)
                    errors.Add($"Operation '{operation.Name}' depth cannot exceed the defined stock height.");
                if (operation.Depth is double depthForPass && operation.StepDown is double stepDown &&
                    double.IsFinite(depthForPass) && double.IsFinite(stepDown) && stepDown > depthForPass)
                    errors.Add($"Operation '{operation.Name}' step-down cannot exceed total depth.");
                if (operation.StepDown is double requestedStepDown && double.IsFinite(requestedStepDown) &&
                    double.IsFinite(tool.MaxStepDown) && tool.MaxStepDown > 0 && requestedStepDown > tool.MaxStepDown)
                    errors.Add($"Operation '{operation.Name}' step-down exceeds tool maximum step-down.");
                if (type is CamOperationType.Profile or CamOperationType.Pocket or CamOperationType.Facing)
                {
                    RequirePositive(operation.StepOver, $"Operation '{operation.Name}' step-over", errors);
                    if (operation.StepOver is double stepOver && double.IsFinite(stepOver) &&
                        double.IsFinite(tool.Diameter) && tool.Diameter > 0 && stepOver > tool.Diameter)
                        errors.Add($"Operation '{operation.Name}' step-over cannot exceed tool diameter.");
                    if (operation.StepOver is double requestedStepOver && double.IsFinite(requestedStepOver) &&
                        double.IsFinite(tool.MaxStepOver) && tool.MaxStepOver > 0 && requestedStepOver > tool.MaxStepOver)
                        errors.Add($"Operation '{operation.Name}' step-over exceeds tool maximum step-over.");
                }
                if (type == CamOperationType.Drilling)
                {
                    RequirePositive(operation.PeckDepth, $"Operation '{operation.Name}' peck depth", errors);
                    if (operation.PeckDepth is double peck && operation.Depth is double drillDepth &&
                        double.IsFinite(peck) && double.IsFinite(drillDepth) && peck > drillDepth)
                        errors.Add($"Operation '{operation.Name}' peck depth cannot exceed total drilling depth.");
                }
                if (operation.StockToLeave is double stockToLeave &&
                    (!double.IsFinite(stockToLeave) || stockToLeave < 0))
                    errors.Add($"Operation '{operation.Name}' stock-to-leave must be zero or positive.");
                if (string.Equals(operation.Type, nameof(CamOperationType.Pocket), StringComparison.OrdinalIgnoreCase) &&
                    operation.StepOver is double pocketStep && pocketStep >= tool.Diameter)
                    errors.Add($"Pocket operation '{operation.Name}' step-over must be smaller than tool diameter.");
            }
        }

        return new CamValidationResult(errors);
    }

    public static IReadOnlyList<double> CalculateDepthPasses(double totalDepth, double stepDown)
    {
        if (!double.IsFinite(totalDepth) || totalDepth <= 0)
            throw new ArgumentOutOfRangeException(nameof(totalDepth), "Total depth must be finite and greater than zero.");
        if (!double.IsFinite(stepDown) || stepDown <= 0)
            throw new ArgumentOutOfRangeException(nameof(stepDown), "Step-down must be finite and greater than zero.");
        var passCount = Math.Ceiling(totalDepth / stepDown);
        if (!double.IsFinite(passCount) || passCount > 100000)
            throw new ArgumentOutOfRangeException(nameof(stepDown), "Depth pass count exceeds the supported safety limit.");
        var passes = new List<double>((int)passCount);
        for (var index = 1; index <= (int)passCount; index++)
            passes.Add(Math.Min(totalDepth, index * stepDown));
        passes[^1] = totalDepth;
        return passes;
    }

    public static IReadOnlyList<ProjectOperation> GetEnabledOperationsInOrder(ProjectDocument project) =>
        project.Operations.Where(operation => operation is not null && operation.Enabled)
            .OrderBy(operation => operation.Order)
            .ThenBy(operation => operation.Id)
            .ToArray();

    private static void RequirePositive(double? value, string label, ICollection<string> errors)
    {
        if (value is null || !double.IsFinite(value.Value) || value.Value <= 0)
            errors.Add($"{label} is required and must be finite and greater than zero.");
    }

    private static void ValidateOptionalPositive(double? value, string label, ICollection<string> errors)
    {
        if (value is not null && (!double.IsFinite(value.Value) || value.Value <= 0))
            errors.Add($"{label} must be null or a finite positive number.");
    }

    private static void ValidateOptionalFinite(double? value, string label, ICollection<string> errors)
    {
        if (value is not null && !double.IsFinite(value.Value))
            errors.Add($"{label} must be finite.");
    }

    private static void RequireFinite(double? value, string label, ICollection<string> errors)
    {
        if (value is null || !double.IsFinite(value.Value))
            errors.Add($"{label} is required and must be explicitly entered as a finite value.");
    }
}
