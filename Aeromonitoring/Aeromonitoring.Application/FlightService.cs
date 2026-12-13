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

        int required = CalculateRequiredBattery(mission);

        if (drone.Battery < required)
            throw new InvalidOperationException(
                $"Недостаточно заряда: нужно {required}%, есть {drone.Battery}%");

        drone.StartFlight();
        journal.Write($"{drone.Name} вылетел. Заряд: {drone.Battery}%");

        var previous = new RoutePoint(0, 0, 0);

        foreach (var point in mission.Points)
        {
            double distance = previous.DistanceTo(point);
            int consumption = (int)Math.Ceiling(distance / 10);
            drone.SpendBattery(consumption);

            journal.Write(
                $"Точка ({point.X}, {point.Y}, высота {point.Altitude}). " +
                $"Участок {distance:F0} м, расход {consumption}%, заряд {drone.Battery}%");

            previous = point;
        }

        drone.ReturnToBase();
        journal.Write($"{drone.Name} возвращается на базу");

        double returnDistance = previous.DistanceTo(new RoutePoint(0, 0, 0));
        int returnConsumption = (int)Math.Ceiling(returnDistance / 10);
        drone.SpendBattery(returnConsumption);

        journal.Write(
            $"Возврат на базу: {returnDistance:F0} м, расход {returnConsumption}%, заряд {drone.Battery}%");

        drone.Land();
        journal.Write($"{drone.Name} вернулся на базу. Заряд: {drone.Battery}%");
    }

    private int CalculateRequiredBattery(Mission mission)
    {
        int total = 0;
        var previous = new RoutePoint(0, 0, 0);

        foreach (var point in mission.Points)
        {
            double distance = previous.DistanceTo(point);
            total += (int)Math.Ceiling(distance / 10);
            previous = point;
        }
        double returnDistance = previous.DistanceTo(new RoutePoint(0, 0, 0));
        total += (int)Math.Ceiling(returnDistance / 10);
        return total;
    }
}