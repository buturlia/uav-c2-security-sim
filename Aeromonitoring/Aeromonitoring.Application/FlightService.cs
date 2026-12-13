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