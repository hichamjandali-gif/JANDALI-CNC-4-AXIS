namespace JandaliCnc4Axis.Core.Calibration;

public enum CalibratedAxis { X, Y, Z, A }
public enum AxisKind { Linear, Rotary }
public enum AxisDirection { Negative = -1, Positive = 1 }

public sealed record AxisCalibrationConfig(
    CalibratedAxis Axis,
    AxisKind Kind,
    double MotorStepsPerRevolution,
    int Microsteps,
    double GearRatio,
    double TravelPerOutputRevolution,
    AxisDirection Direction,
    double Backlash,
    double SoftMinimum,
    double SoftMaximum)
{
    public double StepsPerUnit =>
        MotorStepsPerRevolution * Microsteps * GearRatio / TravelPerOutputRevolution;

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (!double.IsFinite(MotorStepsPerRevolution) || MotorStepsPerRevolution <= 0) errors.Add("Motor steps/revolution must be finite and positive.");
        if (Microsteps <= 0) errors.Add("Microsteps must be positive.");
        if (!double.IsFinite(GearRatio) || GearRatio <= 0) errors.Add("Gear ratio must be finite and positive.");
        if (!double.IsFinite(TravelPerOutputRevolution) || TravelPerOutputRevolution <= 0) errors.Add("Travel per output revolution must be finite and positive.");
        if (!double.IsFinite(Backlash) || Backlash < 0) errors.Add("Backlash must be finite and non-negative.");
        if (!double.IsFinite(SoftMinimum) || !double.IsFinite(SoftMaximum) || SoftMinimum >= SoftMaximum) errors.Add("Soft travel limits must be finite and minimum must be below maximum.");
        if (Kind == AxisKind.Rotary && Axis != CalibratedAxis.A) errors.Add("Only axis A may use rotary calibration in this phase.");
        if (Kind == AxisKind.Linear && Axis == CalibratedAxis.A) errors.Add("Axis A must use rotary calibration.");
        return errors;
    }
}

public sealed record AxisCalibrationResult(bool Accepted, double StepsPerUnit, long TargetSteps,
    double CompensatedPosition, string Code, string Message);

public sealed class CalibrationEngine
{
    private readonly Dictionary<CalibratedAxis, AxisDirection> _lastDirection = new();

    public double CalculateStepsPerUnit(AxisCalibrationConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        var errors = config.Validate();
        if (errors.Count != 0) throw new ArgumentException(string.Join(" ", errors), nameof(config));
        var value = config.StepsPerUnit;
        if (!double.IsFinite(value) || value <= 0) throw new ArgumentException("Calculated steps per unit is invalid.", nameof(config));
        return value;
    }

    public AxisCalibrationResult CalculateTarget(AxisCalibrationConfig config, double commandedPosition,
        double previousPosition)
    {
        ArgumentNullException.ThrowIfNull(config);
        var stepsPerUnit = CalculateStepsPerUnit(config);
        if (!double.IsFinite(commandedPosition) || !double.IsFinite(previousPosition))
            return Reject(stepsPerUnit, "NON_FINITE_POSITION", "Positions must be finite.");
        if (commandedPosition < config.SoftMinimum || commandedPosition > config.SoftMaximum)
            return Reject(stepsPerUnit, "SOFT_LIMIT", "Commanded position is outside configured travel limits.");

        var direction = commandedPosition > previousPosition ? AxisDirection.Positive :
            commandedPosition < previousPosition ? AxisDirection.Negative :
            _lastDirection.GetValueOrDefault(config.Axis, AxisDirection.Positive);
        var reversed = _lastDirection.TryGetValue(config.Axis, out var prior) && prior != direction;
        var compensated = commandedPosition + (reversed ? (int)direction * config.Backlash : 0d);
        if (compensated < config.SoftMinimum || compensated > config.SoftMaximum)
            return Reject(stepsPerUnit, "BACKLASH_EXCEEDS_TRAVEL", "Backlash correction would exceed configured travel limits.");

        _lastDirection[config.Axis] = direction;
        var signedSteps = compensated * stepsPerUnit * (int)config.Direction;
        if (!double.IsFinite(signedSteps) || signedSteps > long.MaxValue || signedSteps < long.MinValue)
            return Reject(stepsPerUnit, "STEP_OVERFLOW", "Calculated step target exceeds supported range.");
        return new AxisCalibrationResult(true, stepsPerUnit, checked((long)Math.Round(signedSteps,
            MidpointRounding.AwayFromZero)), compensated, "OK", "Calibration target calculated; no hardware command was sent.");
    }

    public void ResetDirectionHistory(CalibratedAxis axis) => _lastDirection.Remove(axis);

    private static AxisCalibrationResult Reject(double steps, string code, string message) =>
        new(false, steps, 0, 0, code, message);
}
