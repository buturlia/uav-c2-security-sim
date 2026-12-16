using Aeromonitoring.Application;
using Aeromonitoring.Domain;

namespace Aeromonitoring.Tests;

public class FleetSimulationTests
{
    private static readonly User Operator = new("Оператор", UserRole.Operator);
    private static readonly DateTimeOffset Start =
        new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Step_ScalesRealTimeByMultiplier()
    {
        var harness = CreateHarness(new[] { new Drone("Дрон-1", DroneType.Multirotor, 100) });

        SimulationTickResult result = harness.Simulation.Step(TimeSpan.FromSeconds(5));

        Assert.Equal(TimeSpan.FromHours(1), result.SimulatedElapsed);
        Assert.Equal(Start.AddHours(1), harness.Clock.GetUtcNow());
    }

    [Fact]
    public void Step_WhenPaused_DoesNotAdvanceClock()
    {
        var harness = CreateHarness(new[] { new Drone("Дрон-1", DroneType.Multirotor, 100) });
        harness.Simulation.TogglePause();

        SimulationTickResult result = harness.Simulation.Step(TimeSpan.FromSeconds(5));

        Assert.Same(SimulationTickResult.Empty, result);
        Assert.Equal(TimeSpan.Zero, result.SimulatedElapsed);
        Assert.Equal(Start, harness.Clock.GetUtcNow());

        harness.Simulation.TogglePause();
        Assert.False(harness.Clock.IsPaused);
    }

    [Fact]
    public void SetTimeMultiplier_UpdatesSettingsAndClock()
    {
        var harness = CreateHarness(new[] { new Drone("Дрон-1", DroneType.Multirotor, 100) });

        harness.Simulation.SetTimeMultiplier(60);

        Assert.Equal(60, harness.Simulation.Settings.TimeMultiplier);
        Assert.Equal(60, harness.Clock.TimeMultiplier);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => harness.Simulation.SetTimeMultiplier(0));
    }

    [Fact]
    public void Step_OnBaseDrone_StartsChargingAndChargesToFull()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 50, PayloadType.Camera);
        var settings = new SimulationSettings(
            timeMultiplier: 60,
            chargingRatePerMinute: 2.0,
            incidentIntensityPerHour: 0);
        var harness = CreateHarness(new[] { drone }, settings: settings);

        harness.Simulation.Step(TimeSpan.FromSeconds(1));

        Assert.Equal(DroneState.Charging, drone.State);
        Assert.Equal(50, drone.BatteryLevel, 3);
        Assert.Contains(harness.Journal.Messages, message => message.Contains("поставлен на зарядку"));

        harness.Simulation.Step(TimeSpan.FromSeconds(1));

        Assert.Equal(DroneState.Charging, drone.State);
        Assert.Equal(52, drone.BatteryLevel, 3);

        harness.Simulation.Step(TimeSpan.FromSeconds(24));

        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Equal(100, drone.BatteryLevel, 3);
        Assert.Contains(harness.Journal.Messages, message => message.Contains("зарядка завершена"));

        harness.Simulation.Step(TimeSpan.FromSeconds(1));

        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Equal(100, drone.BatteryLevel, 3);
    }

    [Fact]
    public void Step_ChargingRate_DependsOnSettings()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 50, PayloadType.Camera);
        var settings = new SimulationSettings(
            timeMultiplier: 60,
            chargingRatePerMinute: 10.0,
            incidentIntensityPerHour: 0);
        var harness = CreateHarness(new[] { drone }, settings: settings);

        harness.Simulation.Step(TimeSpan.FromSeconds(1));
        harness.Simulation.Step(TimeSpan.FromSeconds(1));

        Assert.Equal(DroneState.Charging, drone.State);
        Assert.Equal(60, drone.BatteryLevel, 3);
    }

    [Fact]
    public void Step_LowBattery_ReturnsToBaseLandsAndChargesOnce()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 40, PayloadType.Camera);
        var settings = new SimulationSettings(
            timeMultiplier: 60,
            chargingRatePerMinute: 2.0,
            incidentIntensityPerHour: 0);
        var harness = CreateHarness(new[] { drone }, settings: settings);
        var mission = new Mission("Далёкий маршрут");
        mission.AddPoint(new RoutePoint(9000, 0, 50));
        mission.AddPoint(new RoutePoint(3000, 0, 50));

        harness.FlightService.StartMission(Operator, drone, mission);

        for (int minute = 1; minute <= 13; minute++)
        {
            SimulationTickResult tick = harness.Simulation.Step(TimeSpan.FromSeconds(1));
            Assert.True(tick.SimulatedElapsed > TimeSpan.Zero);
            Assert.Equal(DroneState.Flying, drone.State);
            Assert.True(drone.BatteryLevel > 20);
        }

        SimulationTickResult alertTick = harness.Simulation.Step(TimeSpan.FromSeconds(1));

        Assert.True(alertTick.HasAlerts);
        Assert.Equal(DroneState.Returning, drone.State);
        Assert.NotNull(harness.FlightService.FindActiveFlight(drone));
        Assert.True(harness.FlightService.FindActiveFlight(drone)!.IsReturning);
        Assert.InRange(drone.BatteryLevel, 18.5, 19.5);
        Assert.Single(harness.Incidents.All);
        Assert.Equal(IncidentType.LowBattery, harness.Incidents.All[0].Type);

        int guard = 0;

        while (drone.State == DroneState.Flying || drone.State == DroneState.Returning)
        {
            harness.Simulation.Step(TimeSpan.FromSeconds(1));
            guard++;
            Assert.True(guard < 15, "Аппарат должен был вернуться на базу");
        }

        Assert.Equal(DroneState.Charging, drone.State);
        Assert.Null(harness.FlightService.FindActiveFlight(drone));
        Assert.Equal(0, drone.Position.X, 3);
        Assert.Equal(0, drone.Position.Y, 3);
        Assert.InRange(drone.BatteryLevel, 9, 11);

        harness.Simulation.Step(TimeSpan.FromSeconds(46));

        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Equal(100, drone.BatteryLevel, 3);
        Assert.Single(harness.Incidents.All, incident => incident.Type == IncidentType.LowBattery);
    }

    [Fact]
    public void Step_AutomaticInterference_TriggersAlarmAndReturn()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100, PayloadType.Camera);
        var settings = new SimulationSettings(
            timeMultiplier: 60,
            chargingRatePerMinute: 2.0,
            incidentIntensityPerHour: 60);
        var harness = CreateHarness(new[] { drone }, settings: settings, randomValue: 1);
        var mission = new Mission("Долгий маршрут");
        mission.AddPoint(new RoutePoint(9000, 0, 50));
        harness.FlightService.StartMission(Operator, drone, mission);

        SimulationTickResult result = harness.Simulation.Step(TimeSpan.FromSeconds(1));

        Assert.True(result.HasAlerts);
        Assert.Equal(ChannelState.Interference, drone.Channel);
        Assert.Equal(21, drone.SignalLevel);
        Assert.Equal(DroneState.Returning, drone.State);
        Assert.True(harness.FlightService.FindActiveFlight(drone)!.IsReturning);
        Assert.Single(harness.Incidents.All);
        Assert.Equal(IncidentType.Interference, harness.Incidents.All[0].Type);
        Assert.Equal(Start.AddMinutes(1), harness.Incidents.All[0].OccurredAt);
        Assert.Contains(result.Messages, message => message.Contains("Сигнал ниже порога 30%"));
        Assert.Contains(result.Messages, message => message.Contains("автоматический возврат"));
    }

    [Fact]
    public void Step_AutomaticForgedCommand_BlocksChannelAndRecordsIncident()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100, PayloadType.Camera);
        var settings = new SimulationSettings(
            timeMultiplier: 60,
            chargingRatePerMinute: 2.0,
            incidentIntensityPerHour: 60);
        var harness = CreateHarness(new[] { drone }, settings: settings, randomValue: 2);
        var mission = new Mission("Долгий маршрут");
        mission.AddPoint(new RoutePoint(9000, 0, 50));
        harness.FlightService.StartMission(Operator, drone, mission);

        SimulationTickResult result = harness.Simulation.Step(TimeSpan.FromSeconds(1));

        Assert.True(result.HasAlerts);
        Assert.Equal(ChannelState.Lost, drone.Channel);
        Assert.Equal(DroneState.Returning, drone.State);
        Assert.Single(harness.Incidents.All);
        Assert.Equal(IncidentType.CommandRejected, harness.Incidents.All[0].Type);
        Assert.Contains("подделки команды", harness.Incidents.All[0].Description);
        Assert.Contains(result.Messages, message => message.Contains("Подделка команды"));
    }

    [Fact]
    public void Step_ZeroIntensity_DoesNotGenerateAutomaticIncidents()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 80, PayloadType.Camera);
        var settings = new SimulationSettings(
            timeMultiplier: 60,
            chargingRatePerMinute: 2.0,
            incidentIntensityPerHour: 0);
        var harness = CreateHarness(new[] { drone }, settings: settings, randomValue: 1);

        for (int i = 0; i < 30; i++)
            harness.Simulation.Step(TimeSpan.FromSeconds(1));

        Assert.Empty(harness.Incidents.All);
        Assert.Equal(ChannelState.Normal, drone.Channel);
    }

    [Fact]
    public void Step_AutomaticIncident_SkipsFailedDrones()
    {
        var failed = new Drone("Дрон-1", DroneType.Multirotor, 80, PayloadType.Camera);
        failed.StartFlight();
        failed.Fail();
        var healthy = new Drone("Дрон-2", DroneType.Multirotor, 100, PayloadType.Camera);
        var settings = new SimulationSettings(
            timeMultiplier: 60,
            chargingRatePerMinute: 2.0,
            incidentIntensityPerHour: 60);
        var harness = CreateHarness(new[] { failed, healthy }, settings: settings, randomValue: 0);

        SimulationTickResult result = harness.Simulation.Step(TimeSpan.FromSeconds(1));

        Assert.True(result.HasAlerts);
        Assert.Equal(DroneState.Failed, failed.State);
        Assert.Equal(ChannelState.Normal, failed.Channel);
        Assert.Equal(ChannelState.Lost, healthy.Channel);
        Assert.Single(harness.Incidents.All);
        Assert.Equal("Дрон-2", harness.Incidents.All[0].DroneName);
        Assert.Equal(IncidentType.CommunicationLoss, harness.Incidents.All[0].Type);
    }

    private static Harness CreateHarness(
        IReadOnlyList<Drone> drones,
        SimulationSettings? settings = null,
        int? randomValue = null)
    {
        var journal = new ListJournal();
        var incidents = new ListIncidentJournal();
        var policy = new SafetyPolicy();
        var simulationSettings = settings ?? new SimulationSettings(incidentIntensityPerHour: 0);
        var clock = new SimulationClock(Start, simulationSettings.TimeMultiplier);
        var flightService = new FlightService(journal, policy);
        var environmentSimulator = new EnvironmentSimulator(
            incidents,
            journal,
            flightService,
            randomValue.HasValue ? new FixedRandom(randomValue.Value) : new Random(12345),
            clock,
            policy);
        var simulation = new FleetSimulation(
            new InMemoryDrones(drones),
            flightService,
            environmentSimulator,
            journal,
            simulationSettings,
            randomValue.HasValue ? new FixedRandom(randomValue.Value) : new Random(54321),
            clock);

        return new Harness(journal, incidents, flightService, clock, simulation);
    }

    private sealed record Harness(
        ListJournal Journal,
        ListIncidentJournal Incidents,
        FlightService FlightService,
        SimulationClock Clock,
        FleetSimulation Simulation);

    private sealed class InMemoryDrones : IDroneRepository
    {
        private readonly IReadOnlyList<Drone> drones;

        public InMemoryDrones(IReadOnlyList<Drone> drones)
        {
            this.drones = drones;
        }

        public IReadOnlyList<Drone> GetAll()
        {
            return drones;
        }

        public Drone? FindByName(string name)
        {
            return drones.FirstOrDefault(drone => drone.Name == name);
        }
    }
}
