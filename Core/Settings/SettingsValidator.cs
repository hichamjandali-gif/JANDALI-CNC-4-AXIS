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
