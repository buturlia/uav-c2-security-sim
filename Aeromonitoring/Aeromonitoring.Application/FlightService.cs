using Aeromonitoring.Domain;

namespace Aeromonitoring.Application;

public class FlightService
{
    private readonly IJournal journal;
    private readonly SafetyPolicy policy;
    private readonly Dictionary<Drone, ActiveFlight> activeFlights = new();

    public FlightService(IJournal journal, SafetyPolicy policy)
    {
        if (journal is null)
            throw new ArgumentNullException(nameof(journal));

        if (policy is null)
            throw new ArgumentNullException(nameof(policy));

        this.journal = journal;
        this.policy = policy;
    }

    public IReadOnlyCollection<ActiveFlight> ActiveFlights => activeFlights.Values;

    public ActiveFlight? FindActiveFlight(Drone drone)
    {
        if (drone is null)
            throw new ArgumentNullException(nameof(drone));

        return activeFlights.TryGetValue(drone, out ActiveFlight? flight) ? flight : null;
    }

    public void Fly(User user, Drone drone, Mission mission)
    {
        if (user is null)
            throw new ArgumentNullException(nameof(user));

        if (drone is null)
            throw new ArgumentNullException(nameof(drone));

        if (mission is null)
            throw new ArgumentNullException(nameof(mission));

        if (!user.CanControlFlight)
            throw new InvalidOperationException("Управлять полётом может только оператор");

        if (!drone.HasConnection)
            throw new InvalidOperationException("Нет связи с дроном");

        if (mission.Points.Count == 0)
            throw new InvalidOperationException("В задании нет точек маршрута");

        string? violation = policy.CheckMission(mission, drone.Position, drone.Speed);

        if (violation is not null)
            throw new InvalidOperationException(violation);

        int required = CalculateRequiredBattery(drone, mission);

        if (drone.Battery < required)
            throw new InvalidOperationException(
                $"Недостаточно заряда: нужно {required}%, есть {drone.Battery}%");

        drone.StartFlight();
        journal.Write($"{drone.Name} вылетел. Заряд: {drone.Battery}%");

        var previous = drone.Position;

        foreach (var point in mission.Points)
        {
            double distance = previous.DistanceTo(point);
            int consumption = BatteryConsumption.Calculate(distance);
            drone.SpendBattery(consumption);
            drone.MoveTo(point);

            journal.Write(
                $"Точка ({point.X}, {point.Y}, высота {point.Altitude}). " +
                $"Участок {distance:F0} м, расход {consumption}%, заряд {drone.Battery}%");

            previous = point;
        }

        drone.ReturnToBase();
        journal.Write($"{drone.Name} возвращается на базу");

        double returnDistance = drone.Position.DistanceTo(new RoutePoint(0, 0, 0));
        int returnConsumption = BatteryConsumption.Calculate(returnDistance);
        drone.SpendBattery(returnConsumption);
        drone.MoveTo(new RoutePoint(0, 0, 0));

        journal.Write(
            $"Возврат на базу: {returnDistance:F0} м, расход {returnConsumption}%, заряд {drone.Battery}%");

        drone.Land();
        journal.Write($"{drone.Name} вернулся на базу. Заряд: {drone.Battery}%");
    }

    public void StartMission(User user, Drone drone, Mission mission)
    {
        if (user is null)
            throw new ArgumentNullException(nameof(user));

        if (drone is null)
            throw new ArgumentNullException(nameof(drone));

        if (mission is null)
            throw new ArgumentNullException(nameof(mission));

        if (!user.CanControlFlight)
            throw new InvalidOperationException("Управлять полётом может только оператор");

        if (!drone.HasConnection)
            throw new InvalidOperationException("Нет связи с дроном");

        if (drone.State != DroneState.OnBase && drone.State != DroneState.Charging)
            throw new InvalidOperationException("Задание можно запустить только для аппарата на базе или зарядке");

        if (mission.Points.Count == 0)
            throw new InvalidOperationException("В задании нет точек маршрута");

        string? violation = policy.CheckMission(mission, drone.Position, drone.Speed);

        if (violation is not null)
            throw new InvalidOperationException(violation);

        int required = CalculateRequiredBatteryByTime(drone, mission);

        if (drone.BatteryLevel + 1e-9 < required)
            throw new InvalidOperationException(
                $"Недостаточно заряда: нужно {required}%, есть {(int)Math.Floor(drone.BatteryLevel + 1e-9)}%");

        if (drone.BatteryLevel <= policy.MinBatteryPercent + 1e-9)
            throw new InvalidOperationException(
                $"Заряд {drone.BatteryLevel:F1}% не выше порога {policy.MinBatteryPercent}%");

        drone.StartFlight();
        activeFlights[drone] = new ActiveFlight(drone, mission.Name, mission.Points);

        journal.Write(
            $"{drone.Name} вылетел по заданию «{mission.Name}». Заряд: {drone.Battery}%");
    }

    public IReadOnlyList<string> Advance(TimeSpan simulatedElapsed)
    {
        if (simulatedElapsed < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(
                nameof(simulatedElapsed),
                "Время не может быть отрицательным");

        var messages = new List<string>();

        if (simulatedElapsed == TimeSpan.Zero)
            return messages;

        foreach (ActiveFlight flight in activeFlights.Values.ToList())
        {
            Drone drone = flight.Drone;

            if (drone.State != DroneState.Flying && drone.State != DroneState.Returning)
            {
                activeFlights.Remove(drone);
                continue;
            }

            AdvanceFlight(flight, drone, simulatedElapsed, messages);
        }

        return messages;
    }

    public bool TryReturnToBase(Drone drone, string reason)
    {
        if (drone is null)
            throw new ArgumentNullException(nameof(drone));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Причина возврата не может быть пустой", nameof(reason));

        if (activeFlights.TryGetValue(drone, out ActiveFlight? flight)
            && drone.State == DroneState.Flying)
        {
            flight.BeginReturn(reason);
            drone.ReturnToBase();
            journal.Write($"{drone.Name}: аварийный возврат на базу ({reason}).");
            return true;
        }

        try
        {
            EmergencyReturnToBase(drone, reason);
            return true;
        }
        catch (InvalidOperationException ex)
        {
            journal.Write($"{drone.Name}: аварийный возврат не выполнен — {ex.Message}");
            return false;
        }
    }

    public void CancelMission(Drone drone)
    {
        if (drone is null)
            throw new ArgumentNullException(nameof(drone));

        if (activeFlights.Remove(drone))
            journal.Write($"{drone.Name}: автоматическое выполнение задания отменено.");
    }

    public void EmergencyReturnToBase(Drone drone, string reason)
    {
        if (drone is null)
            throw new ArgumentNullException(nameof(drone));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Причина возврата не может быть пустой", nameof(reason));

        if (drone.State != DroneState.Flying)
            throw new InvalidOperationException("Аварийный возврат возможен только из полёта");

        var basePoint = new RoutePoint(0, 0, 0);
        double distance = drone.Position.DistanceTo(basePoint);
        int consumption = BatteryConsumption.Calculate(distance);

        if (drone.Battery < consumption)
            throw new InvalidOperationException(
                $"Недостаточно заряда для возврата: нужно {consumption}%, есть {drone.Battery}%");

        drone.ReturnToBase();
        drone.SpendBattery(consumption);
        drone.MoveTo(basePoint);
        drone.Land();

        journal.Write(
            $"{drone.Name}: аварийный возврат на базу ({reason}). " +
            $"Участок {distance:F0} м, расход {consumption}%, заряд {drone.Battery}%");
    }

    private void AdvanceFlight(
        ActiveFlight flight,
        Drone drone,
        TimeSpan elapsed,
        List<string> messages)
    {
        var basePoint = new RoutePoint(0, 0, 0);
        TimeSpan remaining = elapsed;
        double ratePerSecond = BatteryConsumption.RatePerMinute(drone.Type, drone.Payload) / 60.0;

        while (remaining > TimeSpan.Zero)
        {
            if (!flight.IsReturning && flight.NextPointIndex >= flight.Route.Count)
                BeginReturn(flight, drone, "маршрут завершён", messages);

            RoutePoint target = flight.IsReturning
                ? basePoint
                : flight.Route[flight.NextPointIndex];

            double distance = drone.Position.DistanceTo(target);

            if (distance < 0.001)
            {
                if (flight.IsReturning)
                {
                    drone.MoveTo(target);
                    CompleteLanding(drone, messages);
                    return;
                }

                flight.AdvanceToNextPoint();
                messages.Add(
                    $"{drone.Name}: достигнута точка {flight.NextPointIndex}/{flight.Route.Count} (заряд {drone.Battery}%).");

                if (flight.NextPointIndex >= flight.Route.Count)
                    BeginReturn(flight, drone, "маршрут завершён", messages);

                continue;
            }

            double secondsToTarget = distance / drone.Speed;
            TimeSpan timeToTarget = TimeSpan.FromSeconds(secondsToTarget);
            double moveSeconds = Math.Min(remaining.TotalSeconds, secondsToTarget);
            double secondsUntilEmpty = ratePerSecond > 0
                ? drone.BatteryLevel / ratePerSecond
                : double.PositiveInfinity;

            if (secondsUntilEmpty < moveSeconds - 1e-9)
            {
                double fraction = secondsToTarget > 0 ? secondsUntilEmpty / secondsToTarget : 0;
                drone.MoveTo(Interpolate(drone.Position, target, fraction));
                drone.SpendBattery(drone.BatteryLevel);
                FailFlight(flight, drone, messages);
                return;
            }

            double consumption = BatteryConsumption.CalculateForTime(
                TimeSpan.FromSeconds(moveSeconds),
                drone.Type,
                drone.Payload);

            drone.SpendBattery(consumption);

            if (remaining < timeToTarget)
            {
                double fraction = moveSeconds / secondsToTarget;
                drone.MoveTo(Interpolate(drone.Position, target, fraction));

                if (drone.BatteryLevel <= 1e-9)
                {
                    drone.SpendBattery(drone.BatteryLevel);
                    FailFlight(flight, drone, messages);
                }

                return;
            }

            drone.MoveTo(target);
            remaining -= timeToTarget;

            if (flight.IsReturning)
            {
                CompleteLanding(drone, messages);
                return;
            }

            flight.AdvanceToNextPoint();
            messages.Add(
                $"{drone.Name}: достигнута точка {flight.NextPointIndex}/{flight.Route.Count} (заряд {drone.Battery}%).");

            if (drone.BatteryLevel <= 1e-9)
            {
                drone.SpendBattery(drone.BatteryLevel);
                FailFlight(flight, drone, messages);
                return;
            }

            if (flight.NextPointIndex >= flight.Route.Count)
                BeginReturn(flight, drone, "маршрут завершён", messages);
        }
    }

    private void BeginReturn(ActiveFlight flight, Drone drone, string reason, List<string> messages)
    {
        flight.BeginReturn(reason);
        drone.ReturnToBase();

        string message = $"{drone.Name}: маршрут задания «{flight.MissionName}» завершён, возврат на базу.";
        messages.Add(message);
        journal.Write(message);
    }

    private void CompleteLanding(Drone drone, List<string> messages)
    {
        drone.Land();
        activeFlights.Remove(drone);

        string message = $"{drone.Name}: посадка на базе. Заряд {drone.Battery}%.";
        messages.Add(message);
        journal.Write($"{drone.Name} вернулся на базу. Заряд: {drone.Battery}%");
    }

    private void FailFlight(ActiveFlight flight, Drone drone, List<string> messages)
    {
        drone.Fail();
        activeFlights.Remove(drone);

        string message = $"{drone.Name}: заряд исчерпан, аппарат перешёл в состояние «Отказ».";
        messages.Add(message);
        journal.Write(
            $"{drone.Name}: заряд исчерпан, аппарат перешёл в состояние «Отказ» (задание «{flight.MissionName}»).");
    }

    private static RoutePoint Interpolate(RoutePoint from, RoutePoint to, double fraction)
    {
        double clamped = Math.Clamp(fraction, 0, 1);

        return new RoutePoint(
            from.X + (to.X - from.X) * clamped,
            from.Y + (to.Y - from.Y) * clamped,
            from.Altitude + (to.Altitude - from.Altitude) * clamped);
    }

    private int CalculateRequiredBattery(Drone drone, Mission mission)
    {
        int total = 0;
        var previous = drone.Position;

        foreach (var point in mission.Points)
        {
            double distance = previous.DistanceTo(point);
            total += BatteryConsumption.Calculate(distance);
            previous = point;
        }

        double returnDistance = previous.DistanceTo(new RoutePoint(0, 0, 0));
        total += BatteryConsumption.Calculate(returnDistance);
        return total;
    }

    private static int CalculateRequiredBatteryByTime(Drone drone, Mission mission)
    {
        double distance = 0;
        var previous = drone.Position;

        foreach (var point in mission.Points)
        {
            distance += previous.DistanceTo(point);
            previous = point;
        }

        distance += previous.DistanceTo(new RoutePoint(0, 0, 0));

        double minutes = distance / drone.Speed / 60.0;
        double required = BatteryConsumption.CalculateForTime(
            TimeSpan.FromMinutes(minutes),
            drone.Type,
            drone.Payload);

        return (int)Math.Ceiling(required - 1e-9);
    }
}
