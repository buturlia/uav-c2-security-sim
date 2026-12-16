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

    public static double CalculateForTime(TimeSpan duration, DroneType type, PayloadType payload)
    {
        if (duration < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(duration), "Длительность не может быть отрицательной");

        return RatePerMinute(type, payload) * duration.TotalMinutes;
    }

    public static double RatePerMinute(DroneType type, PayloadType payload)
    {
        double baseRate = type switch
        {
            DroneType.Multirotor => 1.5,
            DroneType.FixedWing => 0.6,
            DroneType.Vtol => 1.0,
            _ => 1.5
        };

        double payloadFactor = payload switch
        {
            PayloadType.Camera => 1.0,
            PayloadType.ThermalImager => 1.3,
            PayloadType.Sensor => 0.9,
            _ => 1.0
        };

        return baseRate * payloadFactor;
    }
}
