namespace JandaliCnc4Axis.Core.Models;

public enum LengthUnit
{
    Millimeter,
    Inch
}

public static class LengthUnitConverter
{
    private const double MillimetersPerInch = 25.4;

    public static double Convert(double value, LengthUnit from, LengthUnit to)
    {
        if (!double.IsFinite(value))
            throw new ArgumentOutOfRangeException(nameof(value), "Value must be finite.");

        if (from == to)
            return value;

        return from == LengthUnit.Millimeter
            ? value / MillimetersPerInch
            : value * MillimetersPerInch;
    }
}
