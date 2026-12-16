using Aeromonitoring.Domain;

namespace Aeromonitoring.Application;

public class EnvironmentSimulator
{
    public const int LowBatteryThreshold = 20;

    private readonly IIncidentJournal incidentJournal;
    private readonly IJournal journal;
    private readonly FlightService flightService;
    private readonly SafetyPolicy policy;
    private readonly Random random;
    private readonly TimeProvider timeProvider;
    private readonly HashSet<Drone> lowBatteryAlerted = new();

    public EnvironmentSimulator(
        IIncidentJournal incidentJournal,
        IJournal journal,
        FlightService flightService,
        Random? random = null,
        TimeProvider? timeProvider = null,
        SafetyPolicy? policy = null)
    {
        if (incidentJournal is null)
            throw new ArgumentNullException(nameof(incidentJournal));

        if (journal is null)
            throw new ArgumentNullException(nameof(journal));

        if (flightService is null)
            throw new ArgumentNullException(nameof(flightService));

        this.incidentJournal = incidentJournal;
        this.journal = journal;
        this.flightService = flightService;
        this.policy = policy ?? new SafetyPolicy();
        this.random = random ?? Random.Shared;
        this.timeProvider = timeProvider ?? TimeProvider.System;
    }

    public SimulationResult Simulate(Drone drone)
    {
        if (drone is null)
            throw new ArgumentNullException(nameof(drone));

        var scenarios = new List<Func<SimulationResult>>();

        if (drone.Channel != ChannelState.Lost)
        {
            scenarios.Add(() => LoseConnection(drone));
            scenarios.Add(() => AddInterference(drone));
        }

        if (drone.Channel != ChannelState.Normal)
            scenarios.Add(() => RestoreConnection(drone));

        if (drone.State == DroneState.Flying || drone.State == DroneState.Returning)
            scenarios.Add(() => SpoofPosition(drone));

        if (scenarios.Count == 0)
            return new SimulationResult("Событий не зафиксировано.");

        Func<SimulationResult> scenario = scenarios[random.Next(scenarios.Count)];
        return scenario();
    }

    public SimulationResult SimulateAutomatic(Drone drone)
    {
        if (drone is null)
            throw new ArgumentNullException(nameof(drone));

        if (drone.Channel == ChannelState.Lost)
            return new SimulationResult("Канал уже заблокирован — требуется восстановление связи.");

        int scenario = random.Next(0, 4);

        return scenario switch
        {
            0 => LoseConnection(drone),
            1 => AddInterference(drone),
            2 => ForgedCommand(drone),
            _ => drone.State is DroneState.Flying or DroneState.Returning
                ? SpoofPosition(drone)
                : AddInterference(drone)
        };
    }

    public SimulationResult? CheckLowBattery(Drone drone)
    {
        if (drone is null)
            throw new ArgumentNullException(nameof(drone));

        if (drone.State != DroneState.Flying
            || drone.BatteryLevel > policy.MinBatteryPercent + 1e-9)
        {
            lowBatteryAlerted.Remove(drone);
            return null;
        }

        if (!lowBatteryAlerted.Add(drone))
            return null;

        Incident incident = Record(
            drone,
            IncidentType.LowBattery,
            $"заряд {drone.BatteryLevel:F1}% ниже порога {policy.MinBatteryPercent}%");

        bool returned = TryEmergencyReturn(drone, "низкий заряд");

        string message = returned
            ? "Низкий заряд: запущен автоматический возврат на базу."
            : "Низкий заряд: автоматический возврат не выполнен.";

        return new SimulationResult(message, incident);
    }

    public SimulationResult RestoreConnection(Drone drone)
    {
        if (drone is null)
            throw new ArgumentNullException(nameof(drone));

        drone.SetChannel(ChannelState.Normal, 100);
        journal.Write($"{drone.Name}: связь восстановлена, уровень сигнала 100%.");

        return new SimulationResult("Связь восстановлена.");
    }

    private SimulationResult LoseConnection(Drone drone)
    {
        drone.SetChannel(ChannelState.Lost, 0);

        Incident incident = Record(
            drone,
            IncidentType.CommunicationLoss,
            "связь с аппаратом потеряна");

        string message = "Потеря связи: канал недоступен.";

        if (drone.State == DroneState.Flying)
        {
            bool returned = TryEmergencyReturn(drone, "потеря связи");
            message += returned
                ? " Запущен аварийный возврат на базу."
                : " Аварийный возврат не выполнен.";
        }

        return new SimulationResult(message, incident);
    }

    private SimulationResult AddInterference(Drone drone)
    {
        int minSignal = Math.Max(0, policy.MinSignalLevel - 10);
        int maxSignal = Math.Min(100, policy.MinSignalLevel + 20);
        int signalLevel = random.Next(minSignal, maxSignal + 1);
        drone.SetChannel(ChannelState.Interference, signalLevel);

        Incident incident = Record(
            drone,
            IncidentType.Interference,
            $"уровень сигнала снижен до {signalLevel}%");

        string message = $"Помехи в канале: уровень сигнала {signalLevel}%.";

        if (drone.State == DroneState.Flying && signalLevel < policy.MinSignalLevel)
        {
            bool returned = TryEmergencyReturn(drone, "низкий уровень сигнала");
            message += returned
                ? $" Сигнал ниже порога {policy.MinSignalLevel}%: запущен автоматический возврат на базу."
                : $" Сигнал ниже порога {policy.MinSignalLevel}%: автоматический возврат не выполнен.";
        }

        return new SimulationResult(message, incident);
    }

    private SimulationResult ForgedCommand(Drone drone)
    {
        drone.SetChannel(ChannelState.Lost, 0);

        Incident incident = Record(
            drone,
            IncidentType.CommandRejected,
            "попытка подделки команды управления: подпись недействительна, канал заблокирован");

        string message = "Подделка команды: канал заблокирован.";

        if (drone.State == DroneState.Flying)
        {
            bool returned = TryEmergencyReturn(drone, "подделка команды");
            message += returned
                ? " Запущен автоматический возврат на базу."
                : " Автоматический возврат не выполнен.";
        }

        return new SimulationResult(message, incident);
    }

    private SimulationResult SpoofPosition(Drone drone)
    {
        int dx = random.Next(-300, 301);
        int dy = random.Next(-300, 301);

        if (dx == 0 && dy == 0)
            dx = 150;

        var fakePoint = new RoutePoint(
            drone.Position.X + dx,
            drone.Position.Y + dy,
            drone.Position.Altitude);

        drone.MoveTo(fakePoint);

        double shift = Math.Sqrt(dx * dx + dy * dy);

        Incident incident = Record(
            drone,
            IncidentType.GpsSpoofing,
            $"GPS-координаты смещены на {shift:F0} м (ΔX={dx}, ΔY={dy})");

        return new SimulationResult(
            $"Подмена GPS: координаты искажены на {shift:F0} м.",
            incident);
    }

    private bool TryEmergencyReturn(Drone drone, string reason)
    {
        return flightService.TryReturnToBase(drone, reason);
    }

    private Incident Record(Drone drone, IncidentType type, string description)
    {
        var incident = new Incident(
            timeProvider.GetUtcNow(),
            drone.Name,
            type,
            description,
            drone.Position.X,
            drone.Position.Y);

        incidentJournal.Record(incident);
        return incident;
    }
}
