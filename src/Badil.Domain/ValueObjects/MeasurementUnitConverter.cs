using Badil.Domain.Common;
using Badil.Domain.Enums;

namespace Badil.Domain.ValueObjects;

/// <summary>
/// Converts only the unit pairs explicitly supported by the Badil MVP.
/// Piece is an independent count unit and cannot be converted to/from mass or volume.
/// </summary>
public static class MeasurementUnitConverter
{
    public static decimal Convert(
        decimal quantity,
        MeasurementUnit from,
        MeasurementUnit to)
    {
        if (quantity < 0)
        {
            throw new DomainException("Quantity cannot be negative.");
        }

        if (!Enum.IsDefined(from) || !Enum.IsDefined(to))
        {
            throw new DomainException("Unsupported measurement unit.");
        }

        if (from == to)
        {
            return quantity;
        }

        return (from, to) switch
        {
            (MeasurementUnit.Kg, MeasurementUnit.Ton) => quantity / 1000m,
            (MeasurementUnit.Ton, MeasurementUnit.Kg) => quantity * 1000m,
            (MeasurementUnit.Liter, MeasurementUnit.CubicMeter) => quantity / 1000m,
            (MeasurementUnit.CubicMeter, MeasurementUnit.Liter) => quantity * 1000m,
            _ => throw new DomainException(
                $"Conversion from {from} to {to} is not supported.")
        };
    }
}
