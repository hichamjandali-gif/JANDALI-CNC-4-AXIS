using JandaliCnc4Axis.Core.Machine;

namespace JandaliCnc4Axis.Core.Settings;

public static class SettingsValidator
{
    private static readonly HashSet<string> KnownAxes =
        new(StringComparer.OrdinalIgnoreCase) { "X", "Y", "Z", "A", "B" };

    public static SettingsValidationResult Validate(ApplicationSettings? settings)
    {
        var errors = new List<string>();
        if (settings is null)
            return new SettingsValidationResult(new[] { "Settings document is empty." });

        if (settings.SchemaVersion != 1)
            errors.Add("Unsupported settings schemaVersion; expected 1.");
        if (settings.Application is null)
            errors.Add("Application section is required.");
        if (settings.Ui is null || settings.Ui.Language is not ("en" or "ar"))
            errors.Add("UI language must be 'en' or 'ar'.");
        if (settings.Machine is null)
            errors.Add("Machine section is required.");
        else
        {
            if (settings.Machine.Units is not ("mm" or "inch"))
                errors.Add("Machine units must be 'mm' or 'inch'.");
            ValidateAxes(settings.Machine.ActiveAxes, "activeAxes", errors, allowFutureBAxis: false);
            ValidateAxes(settings.Machine.PreparedAxes, "preparedAxes", errors, allowFutureBAxis: true);
            if (settings.Machine.ActiveAxes is not null && settings.Machine.PreparedAxes is not null)
            {
                foreach (var axis in settings.Machine.ActiveAxes)
                    if (!settings.Machine.PreparedAxes.Contains(axis, StringComparer.OrdinalIgnoreCase))
                        errors.Add($"Active axis '{axis}' must also appear in preparedAxes.");
            }
        }

        if (settings.MachineSetup is null)
            errors.Add("Machine setup section is required.");
        else
        {
            if (settings.MachineSetup.AxisMode is not ("ThreeAxis" or "FourAxis"))
                errors.Add("Machine setup axisMode must be ThreeAxis or FourAxis.");
            if (settings.MachineSetup.WorkOffsets is null)
                errors.Add("Machine setup workOffsets are required.");
            else
            {
                foreach (var code in Enumerable.Range(54, 6).Select(x => x.ToString()))
                {
                    if (!settings.MachineSetup.WorkOffsets.TryGetValue(code, out var offset) || offset is null ||
                        !double.IsFinite(offset.X) || !double.IsFinite(offset.Y) || !double.IsFinite(offset.Z))
                        errors.Add($"Work offset G{code} must contain finite X/Y/Z values.");
                }
            }
            if (settings.MachineSetup.ToolTable is null)
                errors.Add("Machine setup toolTable is required.");
            else foreach (var entry in settings.MachineSetup.ToolTable)
            {
                if (!int.TryParse(entry.Key, out var tool) || tool < 1 || tool > 9999 ||
                    entry.Value is null || !double.IsFinite(entry.Value.H) || entry.Value.H < 0 ||
                    !double.IsFinite(entry.Value.D) || entry.Value.D < 0)
                    errors.Add($"Tool table entry '{entry.Key}' must have a valid tool number and finite non-negative H/D values.");
            }
        }

        if (settings.MotionPlanner is null)
            errors.Add("Motion planner settings section is required.");
        else
        {
            var planner = settings.MotionPlanner;
            if (planner.CurveType is not ("Trapezoidal" or "SCurve"))
                errors.Add("Motion planner curveType must be Trapezoidal or SCurve.");
            if (!double.IsFinite(planner.SamplePeriodSeconds) || planner.SamplePeriodSeconds <= 0 ||
                planner.SamplePeriodSeconds > 1)
                errors.Add("Motion planner samplePeriodSeconds must be finite and in (0, 1].");
            if (!double.IsFinite(planner.JunctionDeviationMm) || planner.JunctionDeviationMm <= 0)
                errors.Add("Motion planner junctionDeviationMm must be finite and positive.");
            if (planner.RotaryRadiusMm.HasValue &&
                (!double.IsFinite(planner.RotaryRadiusMm.Value) || planner.RotaryRadiusMm.Value <= 0))
                errors.Add("Motion planner rotaryRadiusMm must be finite and positive when configured.");
            if (planner.AAxisEnabled && !planner.FourAxisEnabled)
                errors.Add("Motion planner A axis cannot be enabled while four-axis planning is disabled.");
            if (planner.AAxisEnabled && settings.MachineSetup?.AxisMode != "FourAxis")
                errors.Add("Motion planner A axis requires machineSetup.axisMode FourAxis.");
            ValidateMotionAxis(planner.X, "X", errors, false);
            ValidateMotionAxis(planner.Y, "Y", errors, false);
            ValidateMotionAxis(planner.Z, "Z", errors, false);
            ValidateMotionAxis(planner.A, "A", errors, planner.AAxisEnabled);
        }

        if (settings.MachineConfiguration is null)
            errors.Add("Machine configuration section is required.");
        else
        {
            var machineValidation = MachineConfigurationValidator.Validate(settings.MachineConfiguration);
            errors.AddRange(machineValidation.Errors.Select(error => "Machine configuration: " + error));
        }

        if (settings.Controller is null)
            errors.Add("Controller section is required.");
        else if (settings.Controller.HardwareMotionEnabled)
            errors.Add("Hardware motion must remain disabled in Phase 6.");

        if (settings.Simulation is null)
            errors.Add("Simulation section is required.");
        else
        {
            if (!settings.Simulation.Enabled)
                errors.Add("Simulation must remain enabled in the Phase 6 safety foundation.");
            if (!double.IsFinite(settings.Simulation.JogStepMm) || settings.Simulation.JogStepMm <= 0)
                errors.Add("Simulation jogStepMm must be a finite positive number.");
            if (!double.IsFinite(settings.Simulation.JogStepDegrees) || settings.Simulation.JogStepDegrees <= 0)
                errors.Add("Simulation jogStepDegrees must be a finite positive number.");
            var mpgAxis = settings.Simulation.MpgAxis;
            if (mpgAxis is not ("X" or "Y" or "Z" or "A"))
                errors.Add("Simulation mpgAxis must be X, Y, Z or A.");
            var linearMpgSteps = new[] { 0.001, 0.01, 0.1, 1d, 10d };
            var rotaryMpgSteps = new[] { 0.001, 0.01, 0.1, 1d, 10d };
            if (!double.IsFinite(settings.Simulation.MpgLinearIncrementMm) ||
                !linearMpgSteps.Any(value => Math.Abs(value - settings.Simulation.MpgLinearIncrementMm) < 1e-9))
                errors.Add("Simulation MPG linear increment must be one of 0.001, 0.01, 0.1, 1 or 10 mm.");
            if (!double.IsFinite(settings.Simulation.MpgRotaryIncrementDegrees) ||
                !rotaryMpgSteps.Any(value => Math.Abs(value - settings.Simulation.MpgRotaryIncrementDegrees) < 1e-9))
                errors.Add("Simulation MPG rotary increment must be one of 0.001, 0.01, 0.1, 1 or 10 degrees.");
            if (settings.Simulation.MpgDetents is < 1 or > 1000)
                errors.Add("Simulation MPG detent count must be between 1 and 1000.");
            if (settings.Simulation.SoftLimitsMm is null ||
                !double.IsFinite(settings.Simulation.SoftLimitsMm.Minimum) ||
                !double.IsFinite(settings.Simulation.SoftLimitsMm.Maximum) ||
                settings.Simulation.SoftLimitsMm.Minimum >= settings.Simulation.SoftLimitsMm.Maximum)
                errors.Add("Simulation soft-limit minimum must be finite and lower than maximum.");
            else if (settings.Simulation.SoftLimitsMm.Minimum > 0 ||
                settings.Simulation.SoftLimitsMm.Maximum < 0)
                errors.Add("Simulation soft limits must include zero for the zero-coordinate operation.");

            if (settings.Simulation.SoftLimitsDegrees is null ||
                !double.IsFinite(settings.Simulation.SoftLimitsDegrees.Minimum) ||
                !double.IsFinite(settings.Simulation.SoftLimitsDegrees.Maximum) ||
                settings.Simulation.SoftLimitsDegrees.Minimum >= settings.Simulation.SoftLimitsDegrees.Maximum)
                errors.Add("Rotary soft-limit minimum must be finite and lower than maximum.");
            else if (settings.Simulation.SoftLimitsDegrees.Minimum > 0 ||
                settings.Simulation.SoftLimitsDegrees.Maximum < 0)
                errors.Add("Rotary soft limits must include zero for the zero-coordinate operation.");
        }

        if (settings.Safety is null)
            errors.Add("Safety section is required.");
        else
        {
            if (!settings.Safety.RequireExternalHardwiredEStop)
                errors.Add("An independent hardwired E-STOP must remain required.");
            if (settings.Safety.AllowMotionWithoutVerifiedProfile)
                errors.Add("Motion without a verified controller profile must remain prohibited.");
        }

        return new SettingsValidationResult(errors);
    }

    private static void ValidateMotionAxis(AxisMotionLimitSettings? axis, string name,
        ICollection<string> errors, bool required)
    {
        if (axis is null)
        {
            if (required) errors.Add($"Motion planner {name} axis limits are required.");
            return;
        }
        var configured = axis.MaximumVelocity != 0 || axis.MaximumAcceleration != 0 ||
            axis.MaximumJerk != 0 || axis.Minimum.HasValue || axis.Maximum.HasValue;
        if (!required && !configured) return;
        if (!double.IsFinite(axis.MaximumVelocity) || axis.MaximumVelocity <= 0 ||
            !double.IsFinite(axis.MaximumAcceleration) || axis.MaximumAcceleration <= 0 ||
            !double.IsFinite(axis.MaximumJerk) || axis.MaximumJerk <= 0)
            errors.Add($"Motion planner {name} maximum velocity, acceleration and jerk must be finite and positive when configured.");
        if ((axis.Minimum.HasValue && !double.IsFinite(axis.Minimum.Value)) ||
            (axis.Maximum.HasValue && !double.IsFinite(axis.Maximum.Value)) ||
            (axis.Minimum.HasValue && axis.Maximum.HasValue && axis.Minimum.Value >= axis.Maximum.Value))
            errors.Add($"Motion planner {name} travel bounds must be finite and minimum must be lower than maximum.");
    }

    private static void ValidateAxes(IReadOnlyCollection<string>? axes, string property,
        ICollection<string> errors, bool allowFutureBAxis)
    {
        if (axes is null || axes.Count == 0)
        {
            errors.Add($"{property} must contain at least one axis.");
            return;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var axis in axes)
        {
            if (string.IsNullOrWhiteSpace(axis) || !KnownAxes.Contains(axis))
                errors.Add($"{property} contains an unknown axis '{axis}'.");
            else if (string.Equals(axis, "B", StringComparison.OrdinalIgnoreCase) && !allowFutureBAxis)
                errors.Add("B is a prepared future axis and cannot be active in the four-axis Phase 6 UI.");
            else if (!seen.Add(axis))
                errors.Add($"{property} contains duplicate axis '{axis}'.");
        }
    }
}
