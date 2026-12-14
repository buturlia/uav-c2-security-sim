using Aeromonitoring.Domain;

namespace Aeromonitoring.Application;

public class FlightService
{
    private readonly IJournal journal;

    public FlightService(IJournal journal)
    {
        this.journal = journal;
    }

    public void Fly(Drone drone, Mission mission)
    {
        if (!drone.HasConnection)
            throw new InvalidOperationException("Нет связи с дроном");

        if (mission.Points.Count == 0)
            throw new InvalidOperationException("В задании нет точек маршрута");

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
}