using Aeromonitoring.Domain;

namespace Aeromonitoring.Tests;

public class IncidentTests
{
    [Fact]
    public void ToString_ContainsDroneTypeAndDescription()
    {
        var incident = new Incident(
            new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero),
            "Дрон-1",
            IncidentType.GpsSpoofing,
            "смещение 30 м");

        string text = incident.ToString();

        Assert.Contains("Дрон-1", text);
        Assert.Contains("подмена GPS", text);
        Assert.Contains("смещение 30 м", text);
    }

    [Fact]
    public void Constructor_EmptyDroneName_Throws()
    {
        Assert.Throws<ArgumentException>(
            () => new Incident(
                DateTimeOffset.UtcNow,
                " ",
                IncidentType.LowBattery,
                "низкий заряд"));
    }
}