
namespace JandaliCnc4Axis.Core.Settings;

public static class MachineAxisMode
{
    public const string ThreeAxis = "ThreeAxis";
    public const string FourAxis = "FourAxis";

    public static IReadOnlyList<string> GetActiveAxes(string mode) =>
        mode == ThreeAxis ? new[] { "X", "Y", "Z" } :
        mode == FourAxis ? new[] { "X", "Y", "Z", "A" } :
        throw new ArgumentOutOfRangeException(nameof(mode), "Axis mode must be ThreeAxis or FourAxis.");

    public static bool IsFourAxis(string mode) => mode == FourAxis;
}
