namespace JandaliCnc4Axis.Core.Profiles;

public enum BoardProfileReadiness
{
    Incomplete,
    Unverified
}

public sealed record BoardProfile(
    string Id,
    string EnglishName,
    string ArabicName,
    string ConnectionType,
    string ConnectionStatus,
    IReadOnlyList<string> SupportedAxes,
    BoardProfileReadiness Readiness)
{
    // Phase 6 is intentionally simulation-only. A valid profile never enables motion.
    public bool HardwareMotionAllowed => false;
}
