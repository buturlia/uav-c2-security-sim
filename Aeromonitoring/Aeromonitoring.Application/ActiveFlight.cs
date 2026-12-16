using Aeromonitoring.Domain;

namespace Aeromonitoring.Application;

public class ActiveFlight
{
    private readonly List<RoutePoint> route;

    public ActiveFlight(Drone drone, string missionName, IEnumerable<RoutePoint> route)
    {
        Drone = drone ?? throw new ArgumentNullException(nameof(drone));

        if (string.IsNullOrWhiteSpace(missionName))
            throw new ArgumentException("Название задания не может быть пустым", nameof(missionName));

        if (route is null)
            throw new ArgumentNullException(nameof(route));

        this.route = route.ToList();

        if (this.route.Count == 0)
            throw new ArgumentException("Маршрут задания не должен быть пустым", nameof(route));

        MissionName = missionName;
    }

    public Drone Drone { get; }

    public string MissionName { get; }

    public IReadOnlyList<RoutePoint> Route => route;

    public int NextPointIndex { get; private set; }

    public bool IsReturning { get; private set; }

    public string ReturnReason { get; private set; } = "";

    public void AdvanceToNextPoint()
    {
        if (NextPointIndex < route.Count)
            NextPointIndex++;
    }

    public void BeginReturn(string reason)
    {
        IsReturning = true;
        ReturnReason = string.IsNullOrWhiteSpace(reason) ? "возврат на базу" : reason;
        NextPointIndex = route.Count;
    }
}
