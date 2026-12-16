using Aeromonitoring.Application;
using Aeromonitoring.Domain;

namespace Aeromonitoring.Tests;

public class FlightServiceSimulationTests
{
    private static readonly User Operator = new("Оператор", UserRole.Operator);
    private static readonly User Admin = new("Администратор", UserRole.Admin);

    [Fact]
    public void StartMission_ValidMission_AdvancesAlongRouteAndLands()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100, PayloadType.Camera);
        var service = CreateService();
        Mission mission = CreateMission(new RoutePoint(900, 0, 0), new RoutePoint(900, 900, 0));

        service.StartMission(Operator, drone, mission);

        Assert.Equal(DroneState.Flying, drone.State);
        Assert.NotNull(service.FindActiveFlight(drone));

        service.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal(450, drone.Position.X, 3);
        Assert.Equal(0, drone.Position.Y, 3);
        Assert.Equal(99.25, drone.BatteryLevel, 3);

        service.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal(900, drone.Position.X, 3);
        Assert.Equal(1, service.FindActiveFlight(drone)!.NextPointIndex);
        Assert.Equal(98.5, drone.BatteryLevel, 3);

        service.Advance(TimeSpan.FromSeconds(60));
        Assert.Equal(2, service.FindActiveFlight(drone)!.NextPointIndex);
        Assert.True(service.FindActiveFlight(drone)!.IsReturning);
        Assert.Equal(DroneState.Returning, drone.State);
        Assert.Equal(97, drone.BatteryLevel, 3);

        service.Advance(TimeSpan.FromSeconds(90));

        double returnDistance = Math.Sqrt(900 * 900 + 900 * 900);
        double expectedBattery = 100 - 1.5 - 1.5 - 1.5 * (returnDistance / 15.0 / 60.0);

        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Null(service.FindActiveFlight(drone));
        Assert.Equal(0, drone.Position.X, 3);
        Assert.Equal(0, drone.Position.Y, 3);
        Assert.Equal(0, drone.Position.Altitude, 3);
        Assert.Equal(expectedBattery, drone.BatteryLevel, 3);
        Assert.Equal(95, drone.Battery);
    }

    [Fact]
    public void StartMission_TimeAndConsumption_DependOnTypeAndPayload()
    {
        var policy = new SafetyPolicy(maxFlightTimeMinutes: 180);
        var fixedWing = new Drone("Самолёт-1", DroneType.FixedWing, 100, PayloadType.ThermalImager);
        var multirotor = new Drone("Мультикоптер-1", DroneType.Multirotor, 100, PayloadType.Camera);
        var service = CreateService(policy);

        fixedWing.SetChannel(ChannelState.Normal, 100);
        var fixedWingMission = new Mission("Дальний маршрут");
        fixedWingMission.AddPoint(new RoutePoint(30000, 0, 0));
        service.StartMission(Operator, fixedWing, fixedWingMission);

        var multirotorMission = new Mission("Дальний маршрут");
        multirotorMission.AddPoint(new RoutePoint(15000, 0, 0));
        service.StartMission(Operator, multirotor, multirotorMission);

        service.Advance(TimeSpan.FromMinutes(10));

        Assert.Equal(18000, fixedWing.Position.X, 1);
        Assert.Equal(100 - 0.6 * 1.3 * 10, fixedWing.BatteryLevel, 3);
        Assert.Equal(9000, multirotor.Position.X, 1);
        Assert.Equal(100 - 1.5 * 10, multirotor.BatteryLevel, 3);
    }

    [Fact]
    public void StartMission_Admin_Throws()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        var service = CreateService();

        var exception = Assert.Throws<InvalidOperationException>(
            () => service.StartMission(Admin, drone, CreateMission(new RoutePoint(900, 0, 0))));

        Assert.Contains("только оператор", exception.Message);
        Assert.Equal(DroneState.OnBase, drone.State);
    }

    [Fact]
    public void StartMission_WithoutConnection_Throws()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        drone.SetChannel(ChannelState.Lost, 0);
        var service = CreateService();

        var exception = Assert.Throws<InvalidOperationException>(
            () => service.StartMission(Operator, drone, CreateMission(new RoutePoint(900, 0, 0))));

        Assert.Contains("Нет связи", exception.Message);
        Assert.Equal(DroneState.OnBase, drone.State);
    }

    [Fact]
    public void StartMission_DroneInFlight_Throws()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        drone.StartFlight();
        var service = CreateService();

        var exception = Assert.Throws<InvalidOperationException>(
            () => service.StartMission(Operator, drone, CreateMission(new RoutePoint(900, 0, 0))));

        Assert.Contains("только для аппарата на базе", exception.Message);
    }

    [Fact]
    public void StartMission_NotEnoughBattery_Throws()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 25, PayloadType.Camera);
        var service = CreateService();
        var mission = new Mission("Далёкий маршрут");
        mission.AddPoint(new RoutePoint(9000, 0, 0));

        var exception = Assert.Throws<InvalidOperationException>(
            () => service.StartMission(Operator, drone, mission));

        Assert.Contains("Недостаточно заряда", exception.Message);
        Assert.Contains("нужно 30%", exception.Message);
        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Null(service.FindActiveFlight(drone));
    }

    [Fact]
    public void StartMission_BatteryAtThreshold_Throws()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 20, PayloadType.Camera);
        var service = CreateService();

        var exception = Assert.Throws<InvalidOperationException>(
            () => service.StartMission(Operator, drone, CreateMission(new RoutePoint(300, 0, 0))));

        Assert.Contains("не выше порога", exception.Message);
        Assert.Equal(DroneState.OnBase, drone.State);
    }

    [Fact]
    public void StartMission_BatteryJustAboveThreshold_UsesActualLevel()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 21, PayloadType.Camera);
        drone.SpendBattery(0.6);
        Assert.Equal(20, drone.Battery);
        Assert.Equal(20.4, drone.BatteryLevel, 3);
        var service = CreateService();

        service.StartMission(Operator, drone, CreateMission(new RoutePoint(300, 0, 0)));

        Assert.Equal(DroneState.Flying, drone.State);
        Assert.NotNull(service.FindActiveFlight(drone));
    }

    [Fact]
    public void StartMission_FromCharging_StartsFlight()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 60, PayloadType.Camera);
        drone.StartCharging();
        var service = CreateService();

        service.StartMission(Operator, drone, CreateMission(new RoutePoint(300, 0, 0)));

        Assert.Equal(DroneState.Flying, drone.State);
        Assert.NotNull(service.FindActiveFlight(drone));
    }

    [Fact]
    public void StartMission_ForbiddenZone_Throws()
    {
        var policy = new SafetyPolicy(
            forbiddenZones: new[] { new GeoZone("Аэропорт", 5000, 0, 1000, true) });
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        var service = CreateService(policy);

        var exception = Assert.Throws<InvalidOperationException>(
            () => service.StartMission(Operator, drone, CreateMission(new RoutePoint(5000, 0, 50))));

        Assert.Contains("запрещённую зону", exception.Message);
        Assert.Equal(DroneState.OnBase, drone.State);
    }

    [Fact]
    public void TryReturnToBase_ActiveFlight_ReturnsAndLands()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100, PayloadType.Camera);
        var journal = new ListJournal();
        var service = CreateService(journal: journal);
        service.StartMission(Operator, drone, CreateMission(new RoutePoint(900, 0, 0)));

        service.Advance(TimeSpan.FromSeconds(30));

        Assert.True(service.TryReturnToBase(drone, "потеря связи"));
        Assert.Equal(DroneState.Returning, drone.State);

        ActiveFlight flight = service.FindActiveFlight(drone)!;
        Assert.True(flight.IsReturning);
        Assert.Equal("потеря связи", flight.ReturnReason);

        service.Advance(TimeSpan.FromSeconds(30));

        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Null(service.FindActiveFlight(drone));
        Assert.Equal(0, drone.Position.X, 3);
        Assert.Equal(98.5, drone.BatteryLevel, 3);
        Assert.Contains(journal.Messages, message => message.Contains("аварийный возврат"));
    }

    [Fact]
    public void TryReturnToBase_WhenReturningAgain_ReturnsFalse()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        var service = CreateService();
        service.StartMission(Operator, drone, CreateMission(new RoutePoint(900, 0, 0)));
        service.TryReturnToBase(drone, "низкий заряд");

        Assert.False(service.TryReturnToBase(drone, "низкий заряд"));
        Assert.Equal(DroneState.Returning, drone.State);
    }

    [Fact]
    public void CancelMission_StopsAutomaticFlight()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        var journal = new ListJournal();
        var service = CreateService(journal: journal);
        service.StartMission(Operator, drone, CreateMission(new RoutePoint(900, 0, 0)));
        service.Advance(TimeSpan.FromSeconds(30));

        service.CancelMission(drone);
        service.Advance(TimeSpan.FromMinutes(5));

        Assert.Null(service.FindActiveFlight(drone));
        Assert.Equal(DroneState.Flying, drone.State);
        Assert.Equal(450, drone.Position.X, 3);
        Assert.Contains(journal.Messages, message => message.Contains("отменено"));
    }

    [Fact]
    public void Advance_BatteryRunsOutMidLeg_TransitionsToFailed()
    {
        var policy = new SafetyPolicy(minBatteryPercent: 0);
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 5, PayloadType.Camera);
        var journal = new ListJournal();
        var service = CreateService(policy, journal);
        service.StartMission(Operator, drone, CreateMission(new RoutePoint(900, 0, 0)));
        drone.SpendBattery(4);

        service.Advance(TimeSpan.FromSeconds(60));

        Assert.Equal(DroneState.Failed, drone.State);
        Assert.Null(service.FindActiveFlight(drone));
        Assert.Equal(0, drone.BatteryLevel, 3);
        Assert.Equal(600, drone.Position.X, 0);
        Assert.Equal(0, drone.Position.Y, 3);
        Assert.Contains(journal.Messages, message => message.Contains("Отказ"));
    }

    [Fact]
    public void Advance_ExactBatteryForReturn_LandsOnBase()
    {
        var policy = new SafetyPolicy(minBatteryPercent: 0);
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 5, PayloadType.Camera);
        var service = CreateService(policy);
        service.StartMission(Operator, drone, CreateMission(new RoutePoint(900, 0, 0)));
        drone.SpendBattery(2);

        service.Advance(TimeSpan.FromSeconds(60));
        Assert.Equal(1, service.FindActiveFlight(drone)!.NextPointIndex);
        Assert.True(service.FindActiveFlight(drone)!.IsReturning);

        service.Advance(TimeSpan.FromSeconds(60));

        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Null(service.FindActiveFlight(drone));
        Assert.Equal(0, drone.Position.X, 3);
        Assert.Equal(0, drone.BatteryLevel, 3);
    }

    [Fact]
    public void Advance_ZeroElapsed_DoesNotMoveDrone()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        var service = CreateService();
        service.StartMission(Operator, drone, CreateMission(new RoutePoint(900, 0, 0)));

        IReadOnlyList<string> messages = service.Advance(TimeSpan.Zero);

        Assert.Empty(messages);
        Assert.Equal(0, drone.Position.X, 3);
    }

    [Fact]
    public void Advance_NegativeElapsed_Throws()
    {
        var service = CreateService();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => service.Advance(TimeSpan.FromSeconds(-1)));
    }

    private static FlightService CreateService(
        SafetyPolicy? policy = null,
        ListJournal? journal = null)
    {
        return new FlightService(journal ?? new ListJournal(), policy ?? new SafetyPolicy());
    }

    private static Mission CreateMission(params RoutePoint[] points)
    {
        var mission = new Mission("Тестовая миссия");

        foreach (RoutePoint point in points)
            mission.AddPoint(point);

        return mission;
    }
}
