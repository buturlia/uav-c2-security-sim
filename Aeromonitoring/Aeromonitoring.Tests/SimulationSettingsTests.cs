using Aeromonitoring.Domain;

namespace Aeromonitoring.Tests;

public class SimulationSettingsTests
{
    [Fact]
    public void Constructor_UsesSimulationDefaults()
    {
        var settings = new SimulationSettings();

        Assert.Equal(720, settings.TimeMultiplier);
        Assert.Equal(2.0, settings.ChargingRatePerMinute);
        Assert.Equal(1.0, settings.IncidentIntensityPerHour);
    }

    [Fact]
    public void Constructor_AppliesCustomValues()
    {
        var settings = new SimulationSettings(
            timeMultiplier: 60,
            chargingRatePerMinute: 1.5,
            incidentIntensityPerHour: 12);

        Assert.Equal(60, settings.TimeMultiplier);
        Assert.Equal(1.5, settings.ChargingRatePerMinute);
        Assert.Equal(12, settings.IncidentIntensityPerHour);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(100000)]
    public void SetTimeMultiplier_OutOfRange_Throws(double value)
    {
        var settings = new SimulationSettings();

        Assert.Throws<ArgumentOutOfRangeException>(() => settings.SetTimeMultiplier(value));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(150)]
    public void SetChargingRatePerMinute_OutOfRange_Throws(double value)
    {
        var settings = new SimulationSettings();

        Assert.Throws<ArgumentOutOfRangeException>(() => settings.SetChargingRatePerMinute(value));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(200)]
    public void SetIncidentIntensityPerHour_OutOfRange_Throws(double value)
    {
        var settings = new SimulationSettings();

        Assert.Throws<ArgumentOutOfRangeException>(() => settings.SetIncidentIntensityPerHour(value));
    }

    [Fact]
    public void SetIncidentIntensityPerHour_Zero_IsAllowed()
    {
        var settings = new SimulationSettings();

        settings.SetIncidentIntensityPerHour(0);

        Assert.Equal(0, settings.IncidentIntensityPerHour);
    }
}
