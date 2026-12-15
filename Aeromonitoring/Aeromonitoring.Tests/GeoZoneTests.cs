using Aeromonitoring.Domain;

namespace Aeromonitoring.Tests;

public class GeoZoneTests
{
    [Fact]
    public void Contains_Inside_ReturnsTrue()
    {
        var zone = new GeoZone("Зона", 100, 100, 50, false);

        Assert.True(zone.Contains(new RoutePoint(120, 100, 0)));
    }

    [Fact]
    public void Contains_Outside_ReturnsFalse()
    {
        var zone = new GeoZone("Зона", 100, 100, 50, false);

        Assert.False(zone.Contains(new RoutePoint(200, 100, 0)));
    }

    [Fact]
    public void Constructor_InvalidRadius_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new GeoZone("Зона", 0, 0, 0, false));
    }
}