namespace Aeromonitoring.Domain;

public class Mission
{
    private readonly List<RoutePoint> points = new();
    private string name;
    private DateTimeOffset departureTime;
    private MissionPriority priority;

    public string Name => name;
    public IReadOnlyList<RoutePoint> Points => points;
    public DateTimeOffset DepartureTime => departureTime;
    public MissionPriority Priority => priority;

    public Mission(
        string name,
        DateTimeOffset? departureTime = null,
        MissionPriority priority = MissionPriority.Normal)
    {
        this.name = ValidateName(name);
        this.departureTime = ValidateDepartureTime(departureTime ?? DateTimeOffset.Now);
        this.priority = ValidatePriority(priority);
    }

    public void Rename(string name)
    {
        this.name = ValidateName(name);
    }

    public void SetDepartureTime(DateTimeOffset departureTime)
    {
        this.departureTime = ValidateDepartureTime(departureTime);
    }

    public void SetPriority(MissionPriority priority)
    {
        this.priority = ValidatePriority(priority);
    }

    public void AddPoint(RoutePoint point)
    {
        if (point is null)
            throw new ArgumentNullException(nameof(point));

        points.Add(point);
    }

    public void RemovePointAt(int index)
    {
        if (index < 0 || index >= points.Count)
            throw new ArgumentOutOfRangeException(nameof(index), "Индекс точки вне маршрута");

        points.RemoveAt(index);
    }

    public void ReplacePoint(int index, RoutePoint point)
    {
        if (point is null)
            throw new ArgumentNullException(nameof(point));

        if (index < 0 || index >= points.Count)
            throw new ArgumentOutOfRangeException(nameof(index), "Индекс точки вне маршрута");

        points[index] = point;
    }

    private static string ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Название задания не может быть пустым", nameof(name));

        return name.Trim();
    }

    private static DateTimeOffset ValidateDepartureTime(DateTimeOffset departureTime)
    {
        if (departureTime == default)
            throw new ArgumentException("Время вылета должно быть задано", nameof(departureTime));

        return departureTime;
    }

    private static MissionPriority ValidatePriority(MissionPriority priority)
    {
        if (!Enum.IsDefined(priority))
            throw new ArgumentOutOfRangeException(nameof(priority), "Неизвестный приоритет задания");

        return priority;
    }
}
