using Aeromonitoring.Domain;

namespace Aeromonitoring.Application;

public class FleetSimulation
{
    private readonly IDroneRepository droneRepository;
    private readonly FlightService flightService;
    private readonly EnvironmentSimulator environmentSimulator;
    private readonly IJournal journal;
    private readonly SimulationSettings settings;
    private readonly Random random;
    private double incidentBudget;

    public FleetSimulation(
        IDroneRepository droneRepository,
        FlightService flightService,
        EnvironmentSimulator environmentSimulator,
        IJournal journal,
        SimulationSettings settings,
        Random? random = null,
        SimulationClock? clock = null)
    {
        this.droneRepository = droneRepository ?? throw new ArgumentNullException(nameof(droneRepository));
        this.flightService = flightService ?? throw new ArgumentNullException(nameof(flightService));
        this.environmentSimulator = environmentSimulator ?? throw new ArgumentNullException(nameof(environmentSimulator));
        this.journal = journal ?? throw new ArgumentNullException(nameof(journal));
        this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
        this.random = random ?? Random.Shared;

        Clock = clock ?? new SimulationClock(timeMultiplier: settings.TimeMultiplier);
        Clock.SetTimeMultiplier(settings.TimeMultiplier);
    }

    public SimulationSettings Settings => settings;

    public SimulationClock Clock { get; }

    public void SetTimeMultiplier(double multiplier)
    {
        settings.SetTimeMultiplier(multiplier);
        Clock.SetTimeMultiplier(multiplier);
    }

    public void TogglePause()
    {
        if (Clock.IsPaused)
            Clock.Resume();
        else
            Clock.Pause();
    }

    public SimulationTickResult Step(TimeSpan realElapsed)
    {
        if (realElapsed < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(realElapsed), "Время не может быть отрицательным");

        TimeSpan simulated = Clock.Advance(realElapsed);

        if (simulated <= TimeSpan.Zero)
            return SimulationTickResult.Empty;

        var messages = new List<string>();
        bool hasAlerts = false;

        messages.AddRange(flightService.Advance(simulated));

        IReadOnlyList<Drone> drones = droneRepository.GetAll();

        foreach (Drone drone in drones)
            ChargeDrone(drone, simulated, messages);

        foreach (Drone drone in drones)
        {
            if (drone.State == DroneState.OnBase && drone.BatteryLevel < 100 - 1e-9)
            {
                drone.StartCharging();

                string message =
                    $"{drone.Name}: поставлен на зарядку (заряд {(int)Math.Floor(drone.BatteryLevel + 1e-9)}%).";
                messages.Add(message);
                journal.Write(message);
            }
        }

        foreach (Drone drone in drones)
        {
            SimulationResult? lowBattery = environmentSimulator.CheckLowBattery(drone);

            if (lowBattery is not null)
            {
                messages.Add(lowBattery.Message);
                hasAlerts = true;
            }
        }

        if (settings.IncidentIntensityPerHour > 0 && drones.Count > 0)
        {
            incidentBudget += settings.IncidentIntensityPerHour * simulated.TotalHours;

            while (incidentBudget >= 1.0 - 1e-9)
            {
                incidentBudget = Math.Max(0, incidentBudget - 1.0);

                List<Drone> candidates = drones
                    .Where(drone => drone.State != DroneState.Failed)
                    .ToList();

                if (candidates.Count == 0)
                    candidates = drones.ToList();

                Drone target = candidates[random.Next(candidates.Count)];
                SimulationResult result = environmentSimulator.SimulateAutomatic(target);

                if (!string.IsNullOrWhiteSpace(result.Message))
                    messages.Add(result.Message);

                if (result.Incident is not null)
                    hasAlerts = true;
            }
        }

        return new SimulationTickResult(simulated, messages, hasAlerts);
    }

    private void ChargeDrone(Drone drone, TimeSpan simulated, List<string> messages)
    {
        if (drone.State != DroneState.Charging)
            return;

        double amount = settings.ChargingRatePerMinute * simulated.TotalMinutes;
        drone.Charge(amount);

        if (drone.BatteryLevel >= 100 - 1e-9)
        {
            drone.CompleteCharging();

            string message = $"{drone.Name}: зарядка завершена, заряд 100%.";
            messages.Add(message);
            journal.Write(message);
        }
    }
}
