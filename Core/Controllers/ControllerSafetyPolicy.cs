namespace JandaliCnc4Axis.Core.Controllers;

/// <summary>
/// Phase 14 is offline-only. Prerequisites can be evaluated, but this phase never
/// grants physical-motion authorization, even if a caller sets every prerequisite.
/// </summary>
public sealed record ControllerSafetyPolicy
{
    public bool HardwareMotionEnabled { get; init; }
    public bool ControllerProfileVerified { get; init; }
    public bool ExternalHardwiredEmergencyStopVerified { get; init; }

    public bool PrerequisitesSatisfied =>
        HardwareMotionEnabled &&
        ControllerProfileVerified &&
        ExternalHardwiredEmergencyStopVerified;

    // Deliberate hard stop for Phase 14. A later hardware phase needs a separately
    // reviewed authorization design; setting these flags cannot enable movement here.
    public bool CanAuthorizePhysicalMotion => false;

    public static ControllerSafetyPolicy OfflineDefault { get; } = new();
}
