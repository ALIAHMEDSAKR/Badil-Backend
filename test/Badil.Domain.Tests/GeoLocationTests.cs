using Badil.Domain.Common;
using Badil.Domain.ValueObjects;

namespace Badil.Domain.Tests
{
    public class GeoLocationTests
    {
        [Fact]
        public void GeoLocationCalculatesKnownLatitudeAndAntipodalDistances()
        {
            var latitudeDistance = new GeoLocation(0, 0)
                .DistanceKmTo(new GeoLocation(1, 0));
            var antipodalDistance = new GeoLocation(0, 0)
                .DistanceKmTo(new GeoLocation(0, 180));

            Assert.Equal(111.1950802335, latitudeDistance, 9);
            Assert.Equal(20015.1144420359, antipodalDistance, 9);
        }

        [Fact]
        public void GeoLocationRejectsInvalidCoordinatesAndAcceptsBoundaries()
        {
            Assert.Throws<DomainException>(() => new GeoLocation(-90.1, 0));
            Assert.Throws<DomainException>(() => new GeoLocation(90.1, 0));
            Assert.Throws<DomainException>(() => new GeoLocation(0, -180.1));
            Assert.Throws<DomainException>(() => new GeoLocation(0, 180.1));
            Assert.Throws<DomainException>(() => new GeoLocation(double.NaN, 0));
            Assert.Throws<DomainException>(() => new GeoLocation(0, double.PositiveInfinity));

            Assert.Equal(-90, new GeoLocation(-90, -180).Latitude);
            Assert.Equal(180, new GeoLocation(90, 180).Longitude);
        }
    }
}