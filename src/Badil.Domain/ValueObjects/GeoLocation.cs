using Badil.Domain.Common;

namespace Badil.Domain.ValueObjects;

public sealed record GeoLocation
{
    private const double EarthRadiusKm = 6371.0088;

    public double Latitude { get; }

    public double Longitude { get; }

    public GeoLocation(double latitude, double longitude)
    {
        if (!double.IsFinite(latitude))
        {
            throw new DomainException("Latitude must be a finite number.");
        }

        if (!double.IsFinite(longitude))
        {
            throw new DomainException("Longitude must be a finite number.");
        }

        if (latitude < -90 || latitude > 90)
        {
            throw new DomainException("Latitude must be between -90 and 90.");
        }

        if (longitude < -180 || longitude > 180)
        {
            throw new DomainException("Longitude must be between -180 and 180.");
        }

        Latitude = latitude;
        Longitude = longitude;
    }

    /// <summary>
    /// Calculates the great-circle distance to another location using Haversine.
    /// Returns an unrounded distance in kilometres.
    /// </summary>
    public double DistanceKmTo(GeoLocation other)
    {
        ArgumentNullException.ThrowIfNull(other);

        var latitude1 = DegreesToRadians(Latitude);
        var latitude2 = DegreesToRadians(other.Latitude);
        var latitudeDelta = DegreesToRadians(other.Latitude - Latitude);
        var longitudeDelta = DegreesToRadians(other.Longitude - Longitude);

        var sinLatitude = Math.Sin(latitudeDelta / 2);
        var sinLongitude = Math.Sin(longitudeDelta / 2);

        var a =
            sinLatitude * sinLatitude +
            Math.Cos(latitude1) * Math.Cos(latitude2) *
            sinLongitude * sinLongitude;

        // Clamp against floating-point drift before taking square roots.
        a = Math.Clamp(a, 0d, 1d);

        var centralAngle = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));

        return EarthRadiusKm * centralAngle;
    }

    private static double DegreesToRadians(double degrees) =>
        degrees * (Math.PI / 180d);
}
