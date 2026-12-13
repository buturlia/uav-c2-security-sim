namespace Aeromonitoring.Domain;

public class RoutePoint
{
    public double X { get; }
    public double Y { get; }
    public double Altitude { get; }

    public RoutePoint(double x, double y, double altitude)
    {
        X = x;
        Y = y;
        Altitude = altitude;
    }

    public double DistanceTo(RoutePoint other)
    {
        double dx = X - other.X;
        double dy = Y - other.Y;
        double dz = Altitude - other.Altitude;
        return Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }
}