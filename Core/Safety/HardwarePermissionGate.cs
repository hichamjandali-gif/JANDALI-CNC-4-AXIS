namespace JandaliCnc4Axis.Core.Safety;

public enum SafetyFault
{
    None, EmergencyStop, LimitSwitchFault, LimitSignalLost, ControllerSignalLost, ProfileUnverified
}

public sealed record HardwareSafetySnapshot(
    bool BoardProfileVerified,
    bool LimitSwitchesHealthy,
    bool LimitSignalPresent,
    bool HomingComplete,
    bool PhysicalEmergencyChainHealthy,
    bool ControllerLinkHealthy,
    bool OperatorExplicitlyEnabled,
    SafetyFault LatchedFault = SafetyFault.None);

public sealed record MotionAuthorization(bool Allowed, string Code, string Reason);

/// <summary>
/// Fail-closed authorization policy. This is a software interlock only, not a
/// safety-rated emergency circuit. It deliberately does not transmit commands.
/// Physical output remains separately disabled pending qualified hardware review.
/// </summary>
public sealed class HardwarePermissionGate
{
    public MotionAuthorization Evaluate(HardwareSafetySnapshot s)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (s.LatchedFault != SafetyFault.None)
            return Deny("FAULT_LATCHED", $"Safety fault is latched: {s.LatchedFault}.");
        if (!s.BoardProfileVerified) return Deny("PROFILE_UNVERIFIED", "Exact board and firmware profile is not verified.");
        if (!s.LimitSwitchesHealthy) return Deny("LIMIT_SWITCH_FAULT", "Limit-switch health is not confirmed.");
        if (!s.LimitSignalPresent) return Deny("LIMIT_SIGNAL_LOST", "Limit-switch signal is absent.");
        if (!s.HomingComplete) return Deny("HOMING_REQUIRED", "Homing has not completed.");
        if (!s.PhysicalEmergencyChainHealthy) return Deny("ESTOP_CHAIN_OPEN", "Independent E-STOP chain is not healthy.");
        if (!s.ControllerLinkHealthy) return Deny("CONTROLLER_LINK_LOST", "Controller link is not healthy.");
        if (!s.OperatorExplicitlyEnabled) return Deny("OPERATOR_ENABLE_REQUIRED", "Operator has not explicitly enabled motion.");
        return new MotionAuthorization(true, "PERMISSION_CHECKS_PASSED",
            "Prerequisites pass in the software model only; physical output remains disabled.");
    }

    public MotionAuthorization EvaluateSignalLoss(HardwareSafetySnapshot current) =>
        Deny("SIGNAL_LOSS_STOP_REQUIRED", "A safety input or controller signal was lost; motion must be inhibited and fault latched.");

    public MotionAuthorization EvaluateEmergencyStop() =>
        Deny("ESTOP_ACTIVE", "Emergency stop is active; remove drive enable through the independent hardwired circuit.");

    private static MotionAuthorization Deny(string code, string reason) => new(false, code, reason);
}
