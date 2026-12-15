namespace Aeromonitoring.Domain;

public class GeoZone
{
    public string Name { get; }
    public double CenterX { get; }
    public double CenterY { get; }
    public double Radius { get; }
    public bool IsForbidden { get; }

    public GeoZone(
        string name,
        double centerX,
        double centerY,
        double radius,
        bool isForbidden)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Название зоны не может быть пустым", nameof(name));

        if (radius <= 0)
            throw new ArgumentOutOfRangeException(nameof(radius), "Радиус зоны должен быть больше нуля");

        Name = name;
        CenterX = centerX;
        CenterY = centerY;
        Radius = radius;
        IsForbidden = isForbidden;
    }

    public bool Contains(RoutePoint point)
    {
        if (point is null)
            throw new ArgumentNullException(nameof(point));

        double dx = point.X - CenterX;
        double dy = point.Y - CenterY;
        return dx * dx + dy * dy <= Radius * Radius;
    }
}