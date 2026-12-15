using Aeromonitoring.Application;
using Aeromonitoring.Domain;

namespace Aeromonitoring.Tests;

public class FlightServiceTests
{
    [Fact]
    public void Fly_WithoutConnection_Throws()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor);
        drone.SetChannel(ChannelState.Lost, 0);
        var service = new FlightService(new ListJournal());

        var exception = Assert.Throws<InvalidOperationException>(
            () => service.Fly(drone, CreateMission()));

        Assert.Contains("Нет связи", exception.Message);
        Assert.Equal(DroneState.OnBase, drone.State);
    }

    [Fact]
    public void Fly_ValidMission_ReturnsToBase()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        var service = new FlightService(new ListJournal());

        service.Fly(drone, CreateMission());

        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Equal(0d, drone.Position.X);
        Assert.Equal(0d, drone.Position.Y);
        Assert.Equal(0d, drone.Position.Altitude);
        Assert.Equal(76, drone.Battery);
    }

    [Fact]
    public void Fly_EmptyMission_Throws()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor);
        var service = new FlightService(new ListJournal());
        var mission = new Mission("Пустая миссия");

        var exception = Assert.Throws<InvalidOperationException>(
            () => service.Fly(drone, mission));

        Assert.Contains("нет точек", exception.Message);
    }

    [Fact]
    public void Fly_NotEnoughBattery_Throws()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 10);
        var service = new FlightService(new ListJournal());

        var exception = Assert.Throws<InvalidOperationException>(
            () => service.Fly(drone, CreateMission()));

        Assert.Contains("Недостаточно заряда", exception.Message);
        Assert.Equal(DroneState.OnBase, drone.State);
    }

    [Fact]
    public void EmergencyReturn_FromFlying_ReturnsAndSpendsBattery()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        drone.StartFlight();
        drone.MoveTo(new RoutePoint(100, 0, 0));
        var service = new FlightService(new ListJournal());

        service.EmergencyReturnToBase(drone, "тест");

        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Equal(0d, drone.Position.X);
        Assert.Equal(90, drone.Battery);
    }

    [Fact]
    public void EmergencyReturn_OnBase_Throws()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        var service = new FlightService(new ListJournal());

        var exception = Assert.Throws<InvalidOperationException>(
            () => service.EmergencyReturnToBase(drone, "тест"));

        Assert.Contains("только из полёта", exception.Message);
    }

    [Fact]
    public void EmergencyReturn_NotEnoughBattery_Throws()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 10);
        drone.StartFlight();
        drone.MoveTo(new RoutePoint(500, 0, 0));
        var service = new FlightService(new ListJournal());

        var exception = Assert.Throws<InvalidOperationException>(
            () => service.EmergencyReturnToBase(drone, "тест"));

        Assert.Contains("Недостаточно заряда", exception.Message);
        Assert.Equal(DroneState.Flying, drone.State);
    }

    [Fact]
    public void EmergencyReturn_EmptyReason_Throws()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        drone.StartFlight();
        var service = new FlightService(new ListJournal());

        Assert.Throws<ArgumentException>(
            () => service.EmergencyReturnToBase(drone, " "));
    }

    private static Mission CreateMission()
    {
        var mission = new Mission("Тестовая миссия");
        mission.AddPoint(new RoutePoint(100, 0, 50));
        return mission;
    }
}