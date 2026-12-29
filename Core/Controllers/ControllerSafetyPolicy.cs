namespace JandaliCnc4Axis.Core.Controllers;

/// <summary>
/// Phase 14 is offline-only. No configuration or profile can enable physical motion.
/// </summary>
public sealed record ControllerSafetyPolicy
{
    public bool HardwareMotionEnabled { get; init; }
    public bool ControllerProfileVerified { get; init; }
    public bool ExternalHardwiredEmergencyStopVerified { get; init; }

    public bool CanAuthorizePhysicalMotion =>
        HardwareMotionEnabled &&
        ControllerProfileVerified &&
        ExternalHardwiredEmergencyStopVerified;

    public static ControllerSafetyPolicy OfflineDefault { get; } = new();
}
