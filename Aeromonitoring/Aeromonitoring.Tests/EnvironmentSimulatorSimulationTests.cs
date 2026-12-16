using Aeromonitoring.Application;
using Aeromonitoring.Domain;

namespace Aeromonitoring.Tests;

public class EnvironmentSimulatorSimulationTests
{
    private static readonly DateTimeOffset FixedNow =
        new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CheckLowBattery_WhenReturnFails_RecordsIncidentOnlyOnce()
    {
        var (simulator, incidents, _) = CreateSimulator(0);
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 5);
        drone.StartFlight();
        drone.MoveTo(new RoutePoint(1000, 0, 0));

        SimulationResult? first = simulator.CheckLowBattery(drone);
        SimulationResult? second = simulator.CheckLowBattery(drone);

        Assert.NotNull(first);
        Assert.Contains("не выполнен", first!.Message);
        Assert.Null(second);
        Assert.Equal(DroneState.Flying, drone.State);
        Assert.Single(incidents.All);
        Assert.Equal(IncidentType.LowBattery, incidents.All[0].Type);
        Assert.Contains("ниже порога 20%", incidents.All[0].Description);
    }

    [Fact]
    public void CheckLowBattery_AfterLanding_CanAlertAgainOnNextFlight()
    {
        var (simulator, incidents, _) = CreateSimulator(0);
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 5);
        drone.StartFlight();
        drone.MoveTo(new RoutePoint(1000, 0, 0));
        simulator.CheckLowBattery(drone);

        drone.Land();
        Assert.Null(simulator.CheckLowBattery(drone));

        drone.StartFlight();
        SimulationResult? result = simulator.CheckLowBattery(drone);

        Assert.NotNull(result);
        Assert.Contains("автоматический возврат", result!.Message);
        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Equal(2, incidents.All.Count);
        Assert.All(incidents.All, incident => Assert.Equal(IncidentType.LowBattery, incident.Type));
    }

    [Fact]
    public void CheckLowBattery_UsesActualBatteryLevel()
    {
        var (simulator, incidents, _) = CreateSimulator(0);
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 21);
        drone.SpendBattery(0.6);
        drone.StartFlight();

        SimulationResult? above = simulator.CheckLowBattery(drone);

        Assert.Null(above);
        Assert.Empty(incidents.All);
        Assert.Equal(DroneState.Flying, drone.State);

        drone.SpendBattery(0.5);
        SimulationResult? below = simulator.CheckLowBattery(drone);

        Assert.NotNull(below);
        Assert.Single(incidents.All);
        Assert.Contains("19,9%", incidents.All[0].Description.Replace('.', ','));
    }

    [Fact]
    public void SimulateAutomatic_InterferenceBelowThreshold_ReturnsFlyingDrone()
    {
        var (simulator, incidents, _) = CreateSimulator(1);
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        drone.StartFlight();
        drone.MoveTo(new RoutePoint(100, 0, 0));

        SimulationResult result = simulator.SimulateAutomatic(drone);

        Assert.Equal(ChannelState.Interference, drone.Channel);
        Assert.Equal(21, drone.SignalLevel);
        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Equal(0, drone.Position.X);
        Assert.Equal(90, drone.Battery);
        Assert.Single(incidents.All);
        Assert.Equal(IncidentType.Interference, incidents.All[0].Type);
        Assert.Equal(FixedNow, incidents.All[0].OccurredAt);
        Assert.Contains("ниже порога 30%", result.Message);
        Assert.Contains("автоматический возврат", result.Message);
    }

    [Fact]
    public void SimulateAutomatic_InterferenceOnBase_DoesNotReturn()
    {
        var (simulator, incidents, _) = CreateSimulator(1);
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);

        SimulationResult result = simulator.SimulateAutomatic(drone);

        Assert.Equal(ChannelState.Interference, drone.Channel);
        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Single(incidents.All);
        Assert.Equal(IncidentType.Interference, incidents.All[0].Type);
        Assert.DoesNotContain("автоматический возврат", result.Message);
    }

    [Fact]
    public void SimulateAutomatic_ForgedCommand_BlocksChannelAndReturnsDrone()
    {
        var (simulator, incidents, journal) = CreateSimulator(2);
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        drone.StartFlight();
        drone.MoveTo(new RoutePoint(100, 0, 0));

        SimulationResult result = simulator.SimulateAutomatic(drone);

        Assert.Equal(ChannelState.Lost, drone.Channel);
        Assert.Equal(0, drone.SignalLevel);
        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Equal(90, drone.Battery);
        Assert.Single(incidents.All);
        Assert.Equal(IncidentType.CommandRejected, incidents.All[0].Type);
        Assert.Contains("подделки команды", incidents.All[0].Description);
        Assert.Contains("Подделка команды", result.Message);
        Assert.Contains("автоматический возврат", result.Message);
        Assert.Contains(journal.Messages, message => message.Contains("подделка команды"));
    }

    [Fact]
    public void SimulateAutomatic_LostChannel_DoesNotDuplicateIncident()
    {
        var (simulator, incidents, _) = CreateSimulator(0);
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        drone.SetChannel(ChannelState.Lost, 0);

        SimulationResult result = simulator.SimulateAutomatic(drone);

        Assert.Empty(incidents.All);
        Assert.Contains("уже заблокирован", result.Message);
        Assert.Null(result.Incident);
    }

    private static (
        EnvironmentSimulator Simulator,
        ListIncidentJournal Incidents,
        ListJournal Journal) CreateSimulator(int randomValue)
    {
        var journal = new ListJournal();
        var incidents = new ListIncidentJournal();
        var flightService = new FlightService(journal, new SafetyPolicy());
        var simulator = new EnvironmentSimulator(
            incidents,
            journal,
            flightService,
            new FixedRandom(randomValue),
            new FixedTimeProvider(FixedNow));

        return (simulator, incidents, journal);
    }
}
