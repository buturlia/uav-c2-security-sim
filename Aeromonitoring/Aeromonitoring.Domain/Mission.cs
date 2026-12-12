namespace Aeromonitoring.Domain;

public class Mission
{
    private readonly List<RoutePoint> points = new();

    public string Name { get; }
    public IReadOnlyList<RoutePoint> Points => points;

    public Mission(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Название задания не может быть пустым");

        Name = name;
    }

    public void AddPoint(RoutePoint point)
    {
        if (point is null)
            throw new ArgumentNullException(nameof(point));

        points.Add(point);
    }
}