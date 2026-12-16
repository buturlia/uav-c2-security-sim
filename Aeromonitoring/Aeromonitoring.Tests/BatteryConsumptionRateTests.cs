using Aeromonitoring.Domain;

namespace Aeromonitoring.Tests;

public class BatteryConsumptionRateTests
{
    [Fact]
    public void RatePerMinute_DependsOnDroneType()
    {
        double multirotor = BatteryConsumption.RatePerMinute(DroneType.Multirotor, PayloadType.Camera);
        double fixedWing = BatteryConsumption.RatePerMinute(DroneType.FixedWing, PayloadType.Camera);
        double vtol = BatteryConsumption.RatePerMinute(DroneType.Vtol, PayloadType.Camera);

        Assert.Equal(1.5, multirotor);
        Assert.Equal(0.6, fixedWing);
        Assert.Equal(1.0, vtol);
        Assert.True(fixedWing < multirotor);
    }

    [Fact]
    public void RatePerMinute_DependsOnPayload()
    {
        double camera = BatteryConsumption.RatePerMinute(DroneType.Multirotor, PayloadType.Camera);
        double thermal = BatteryConsumption.RatePerMinute(DroneType.Multirotor, PayloadType.ThermalImager);
        double sensor = BatteryConsumption.RatePerMinute(DroneType.Multirotor, PayloadType.Sensor);

        Assert.Equal(1.5, camera);
        Assert.Equal(1.95, thermal, 3);
        Assert.Equal(1.35, sensor, 3);
        Assert.True(thermal > camera);
        Assert.True(sensor < camera);
    }

    [Fact]
    public void CalculateForTime_ProportionalToDuration()
    {
        double halfHour = BatteryConsumption.CalculateForTime(
            TimeSpan.FromMinutes(30),
            DroneType.Multirotor,
            PayloadType.Camera);

        Assert.Equal(45, halfHour, 3);
    }

    [Fact]
    public void CalculateForTime_NegativeDuration_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => BatteryConsumption.CalculateForTime(
                TimeSpan.FromSeconds(-1),
                DroneType.Multirotor,
                PayloadType.Camera));
    }
}
