using Aeromonitoring.Domain;

namespace Aeromonitoring.Tests;

public class SafetyPolicyTests
{
    [Fact]
    public void CheckPoint_ValidPoint_ReturnsNull()
    {
        var policy = new SafetyPolicy();

        string? error = policy.CheckPoint(new RoutePoint(50, 50, 50));

        Assert.Null(error);
    }

    [Fact]
    public void CheckPoint_AltitudeAboveLimit_ReturnsError()
    {
        var policy = new SafetyPolicy(maxAltitude: 120);

        string? error = policy.CheckPoint(new RoutePoint(0, 0, 150));

        Assert.NotNull(error);
        Assert.Contains("превышает лимит", error);
    }

    [Fact]
    public void CheckPoint_ForbiddenZone_ReturnsError()
    {
        var policy = new SafetyPolicy(
            forbiddenZones: new[]
            {
                new GeoZone("Зона аэропорта", 100, 0, 50, true)
            });

        string? error = policy.CheckPoint(new RoutePoint(100, 0, 50));

        Assert.NotNull(error);
        Assert.Contains("запрещённую зону", error);
    }

    [Fact]
    public void CheckPoint_OutsideAllowedZone_ReturnsError()
    {
        var policy = new SafetyPolicy(
            allowedZones: new[]
            {
                new GeoZone("Разрешённая зона", 0, 0, 100, false)
            });

        string? inside = policy.CheckPoint(new RoutePoint(50, 0, 50));
        string? outside = policy.CheckPoint(new RoutePoint(200, 0, 50));

        Assert.Null(inside);
        Assert.NotNull(outside);
        Assert.Contains("вне разрешённой зоны", outside);
    }

    [Fact]
    public void CheckMission_ValidMission_ReturnsNull()
    {
        var policy = new SafetyPolicy();
        var mission = new Mission("Короткая миссия");
        mission.AddPoint(new RoutePoint(50, 0, 50));

        string? error = policy.CheckMission(
            mission,
            new RoutePoint(0, 0, 0),
            15);

        Assert.Null(error);
    }

    [Fact]
    public void CheckMission_TooLong_ReturnsError()
    {
        var policy = new SafetyPolicy(maxFlightTimeMinutes: 1);
        var mission = new Mission("Долгая миссия");
        mission.AddPoint(new RoutePoint(5000, 0, 50));

        string? error = policy.CheckMission(
            mission,
            new RoutePoint(0, 0, 0),
            15);

        Assert.NotNull(error);
        Assert.Contains("время полёта", error);
    }
}