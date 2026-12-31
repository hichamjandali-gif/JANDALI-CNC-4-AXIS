
using System.Globalization;
using JandaliCnc4Axis.Core.Cam;

namespace JandaliCnc4Axis.Core.Settings;

public static class MachineSetupInterpreterOptionsFactory
{
    public static UnifiedGCodeOptions Create(MachineSetupSettings setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        return new UnifiedGCodeOptions
        {
            WorkOffsets = setup.WorkOffsets.Where(item => item.Value.Enabled).ToDictionary(
                item => int.Parse(item.Key, CultureInfo.InvariantCulture),
                item => new GCodeOffset(item.Value.X, item.Value.Y, item.Value.Z)),
            ToolLengthOffsets = setup.ToolTable.ToDictionary(
                item => int.Parse(item.Key, CultureInfo.InvariantCulture), item => item.Value.H),
            ToolDiameterOffsets = setup.ToolTable.ToDictionary(
                item => int.Parse(item.Key, CultureInfo.InvariantCulture), item => item.Value.D)
        };
    }
}
