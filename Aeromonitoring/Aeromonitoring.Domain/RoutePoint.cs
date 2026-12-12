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
}