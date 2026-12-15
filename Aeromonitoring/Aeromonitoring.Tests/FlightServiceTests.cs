using Aeromonitoring.Application;
using Aeromonitoring.Domain;

namespace Aeromonitoring.Tests;

public class FlightServiceTests
{
    private static readonly User Operator = new("Оператор", UserRole.Operator);
    private static readonly User Admin = new("Администратор", UserRole.Admin);

    [Fact]
    public void Fly_WithoutConnection_Throws()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor);
        drone.SetChannel(ChannelState.Lost, 0);
        var service = CreateService();

        var exception = Assert.Throws<InvalidOperationException>(
            () => service.Fly(Operator, drone, CreateMission()));

        Assert.Contains("Нет связи", exception.Message);
        Assert.Equal(DroneState.OnBase, drone.State);
    }

    [Fact]
    public void Fly_ValidMission_ReturnsToBase()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        var service = CreateService();

        service.Fly(Operator, drone, CreateMission());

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
        var service = CreateService();
        var mission = new Mission("Пустая миссия");

        var exception = Assert.Throws<InvalidOperationException>(
            () => service.Fly(Operator, drone, mission));

        Assert.Contains("нет точек", exception.Message);
    }

    [Fact]
    public void Fly_NotEnoughBattery_Throws()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 10);
        var service = CreateService();

        var exception = Assert.Throws<InvalidOperationException>(
            () => service.Fly(Operator, drone, CreateMission()));

        Assert.Contains("Недостаточно заряда", exception.Message);
        Assert.Equal(DroneState.OnBase, drone.State);
    }

    [Fact]
    public void Fly_Admin_Throws()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        var service = CreateService();

        var exception = Assert.Throws<InvalidOperationException>(
            () => service.Fly(Admin, drone, CreateMission()));

        Assert.Contains("только оператор", exception.Message);
        Assert.Equal(DroneState.OnBase, drone.State);
    }

    [Fact]
    public void Fly_AltitudeAboveLimit_Throws()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        var service = CreateService();
        var mission = new Mission("Слишком высоко");
        mission.AddPoint(new RoutePoint(50, 0, 150));

        var exception = Assert.Throws<InvalidOperationException>(
            () => service.Fly(Operator, drone, mission));

        Assert.Contains("превышает лимит", exception.Message);
        Assert.Equal(DroneState.OnBase, drone.State);
    }

    [Fact]
    public void Fly_ForbiddenZone_Throws()
    {
        var policy = new SafetyPolicy(
            forbiddenZones: new[]
            {
                new GeoZone("Зона аэропорта", 300, 0, 40, true)
            });

        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        var service = CreateService(policy);
        var mission = new Mission("Полёт в запретную зону");
        mission.AddPoint(new RoutePoint(300, 0, 50));

        var exception = Assert.Throws<InvalidOperationException>(
            () => service.Fly(Operator, drone, mission));

        Assert.Contains("запрещённую зону", exception.Message);
        Assert.Equal(DroneState.OnBase, drone.State);
    }

    [Fact]
    public void Fly_TooLongMission_Throws()
    {
        var policy = new SafetyPolicy(maxFlightTimeMinutes: 1);
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        var service = CreateService(policy);
        var mission = new Mission("Долгая миссия");
        mission.AddPoint(new RoutePoint(5000, 0, 50));

        var exception = Assert.Throws<InvalidOperationException>(
            () => service.Fly(Operator, drone, mission));

        Assert.Contains("время полёта", exception.Message);
        Assert.Equal(DroneState.OnBase, drone.State);
    }

    [Fact]
    public void EmergencyReturn_FromFlying_ReturnsAndSpendsBattery()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        drone.StartFlight();
        drone.MoveTo(new RoutePoint(100, 0, 0));
        var service = CreateService();

        service.EmergencyReturnToBase(drone, "тест");

        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Equal(0d, drone.Position.X);
        Assert.Equal(90, drone.Battery);
    }

    [Fact]
    public void EmergencyReturn_OnBase_Throws()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        var service = CreateService();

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
        var service = CreateService();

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
        var service = CreateService();

        Assert.Throws<ArgumentException>(
            () => service.EmergencyReturnToBase(drone, " "));
    }

    private static FlightService CreateService(SafetyPolicy? policy = null)
    {
        return new FlightService(new ListJournal(), policy ?? new SafetyPolicy());
    }

    private static Mission CreateMission()
    {
        var mission = new Mission("Тестовая миссия");
        mission.AddPoint(new RoutePoint(100, 0, 50));
        return mission;
    }
}