namespace Aeromonitoring.Domain;

public static class BatteryConsumption
{
    private const double MetersPerPercent = 10;

    public static int Calculate(double distance)
    {
        if (distance < 0)
            throw new ArgumentOutOfRangeException(nameof(distance), "Расстояние не может быть отрицательным");

        return (int)Math.Ceiling(distance / MetersPerPercent);
    }
}