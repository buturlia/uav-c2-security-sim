using Aeromonitoring.Domain;

namespace Aeromonitoring.Tests;

public class DroneSimulationTests
{
    [Fact]
    public void Constructor_DefaultPayload_IsCamera()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor);

        Assert.Equal(PayloadType.Camera, drone.Payload);
    }

    [Fact]
    public void Battery_RoundsFractionalLevel()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 50);

        drone.SpendBattery(0.4);
        Assert.Equal(50, drone.Battery);

        drone.SpendBattery(0.3);
        Assert.Equal(49, drone.Battery);
        Assert.Equal(49.3, drone.BatteryLevel, 3);
    }

    [Fact]
    public void StartCharging_AndCompleteCharging_RestoresFullBattery()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 40, PayloadType.ThermalImager);

        drone.StartCharging();

        Assert.Equal(DroneState.Charging, drone.State);

        drone.Charge(25.5);

        Assert.Equal(65.5, drone.BatteryLevel, 3);

        drone.CompleteCharging();

        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Equal(100, drone.Battery);
        Assert.Equal(100, drone.BatteryLevel);
    }

    [Fact]
    public void StartCharging_OnFullBattery_Throws()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);

        Assert.Throws<InvalidOperationException>(() => drone.StartCharging());
    }

    [Fact]
    public void StartFlight_FromCharging_IsAllowed()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 50);
        drone.StartCharging();

        drone.StartFlight();

        Assert.Equal(DroneState.Flying, drone.State);
    }

    [Fact]
    public void Fail_FromFlying_SetsFailedState()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 50);
        drone.StartFlight();

        drone.Fail();

        Assert.Equal(DroneState.Failed, drone.State);
    }

    [Fact]
    public void Fail_OnBase_Throws()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 50);

        Assert.Throws<InvalidOperationException>(() => drone.Fail());
    }

    [Fact]
    public void Land_ReturnsDroneToBasePoint()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        drone.StartFlight();
        drone.MoveTo(new RoutePoint(120, 80, 50));

        drone.Land();

        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Equal(0, drone.Position.X);
        Assert.Equal(0, drone.Position.Y);
        Assert.Equal(0, drone.Position.Altitude);
    }

    [Fact]
    public void SpendBatteryAndCharge_InvalidAmounts_Throw()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 50);

        Assert.Throws<ArgumentException>(() => drone.SpendBattery(-1));
        Assert.Throws<ArgumentException>(() => drone.Charge(-1));
    }
}
