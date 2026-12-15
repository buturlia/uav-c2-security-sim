using Aeromonitoring.Application;
using Aeromonitoring.Domain;

namespace Aeromonitoring.Tests;

public class EnvironmentSimulatorTests
{
    private static readonly DateTimeOffset FixedNow =
        new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Simulate_LoseConnection_WhileFlying_ReturnsToBase()
    {
        var (simulator, incidents, _) = CreateSimulator(0);
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        drone.StartFlight();
        drone.MoveTo(new RoutePoint(100, 0, 0));

        SimulationResult result = simulator.Simulate(drone);

        Assert.Equal(ChannelState.Lost, drone.Channel);
        Assert.False(drone.HasConnection);
        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Equal(0d, drone.Position.X);
        Assert.Equal(90, drone.Battery);
        Assert.Single(incidents.All);
        Assert.Equal(IncidentType.CommunicationLoss, incidents.All[0].Type);
        Assert.Contains("аварийный возврат", result.Message);
    }

    [Fact]
    public void Simulate_LoseConnection_OnBase_StaysOnBase()
    {
        var (simulator, incidents, _) = CreateSimulator(0);
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);

        SimulationResult result = simulator.Simulate(drone);

        Assert.Equal(ChannelState.Lost, drone.Channel);
        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Single(incidents.All);
        Assert.Equal(IncidentType.CommunicationLoss, incidents.All[0].Type);
        Assert.DoesNotContain("аварийный возврат", result.Message);
    }

    [Fact]
    public void Simulate_Interference_SetsLowSignal()
    {
        var (simulator, incidents, _) = CreateSimulator(1);
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);

        SimulationResult result = simulator.Simulate(drone);

        Assert.Equal(ChannelState.Interference, drone.Channel);
        Assert.InRange(drone.SignalLevel, 20, 50);
        Assert.Single(incidents.All);
        Assert.Equal(IncidentType.Interference, incidents.All[0].Type);
        Assert.Contains("Помехи", result.Message);
    }

    [Fact]
    public void Simulate_GpsSpoofing_MovesPosition()
    {
        var (simulator, incidents, _) = CreateSimulator(2);
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        drone.StartFlight();

        SimulationResult result = simulator.Simulate(drone);

        Assert.Equal(DroneState.Flying, drone.State);
        Assert.True(drone.Position.X != 0 || drone.Position.Y != 0);
        Assert.Single(incidents.All);
        Assert.Equal(IncidentType.GpsSpoofing, incidents.All[0].Type);
        Assert.Contains("Подмена GPS", result.Message);
    }

    [Fact]
    public void Simulate_UsesInjectedTimeProvider()
    {
        var (simulator, incidents, _) = CreateSimulator(0);
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);

        simulator.Simulate(drone);

        Assert.Single(incidents.All);
        Assert.Equal(FixedNow, incidents.All[0].OccurredAt);
    }

    [Fact]
    public void CheckLowBattery_FlyingLowBattery_ReturnsToBase()
    {
        var (simulator, incidents, _) = CreateSimulator(0);
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 15);
        drone.StartFlight();

        SimulationResult? result = simulator.CheckLowBattery(drone);

        Assert.NotNull(result);
        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Single(incidents.All);
        Assert.Equal(IncidentType.LowBattery, incidents.All[0].Type);
        Assert.Contains("автоматический возврат", result!.Message);
    }

    [Fact]
    public void CheckLowBattery_BatteryAboveThreshold_ReturnsNull()
    {
        var (simulator, incidents, _) = CreateSimulator(0);
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 21);
        drone.StartFlight();

        SimulationResult? result = simulator.CheckLowBattery(drone);

        Assert.Null(result);
        Assert.Empty(incidents.All);
        Assert.Equal(DroneState.Flying, drone.State);
    }

    [Fact]
    public void CheckLowBattery_OnBase_ReturnsNull()
    {
        var (simulator, incidents, _) = CreateSimulator(0);
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 10);

        SimulationResult? result = simulator.CheckLowBattery(drone);

        Assert.Null(result);
        Assert.Empty(incidents.All);
    }

    [Fact]
    public void RestoreConnection_SetsNormalChannel()
    {
        var (simulator, incidents, _) = CreateSimulator(0);
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100);
        drone.SetChannel(ChannelState.Lost, 0);

        SimulationResult result = simulator.RestoreConnection(drone);

        Assert.Equal(ChannelState.Normal, drone.Channel);
        Assert.Equal(100, drone.SignalLevel);
        Assert.Empty(incidents.All);
        Assert.Contains("восстановлена", result.Message);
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