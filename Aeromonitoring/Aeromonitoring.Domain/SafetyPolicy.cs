namespace Aeromonitoring.Domain;

public class SafetyPolicy
{
    public double MaxAltitude { get; }
    public double MaxFlightTimeMinutes { get; }
    public int MinBatteryPercent { get; }
    public int MinSignalLevel { get; }
    public IReadOnlyList<GeoZone> AllowedZones { get; }
    public IReadOnlyList<GeoZone> ForbiddenZones { get; }

    public SafetyPolicy(
        double maxAltitude = 120,
        double maxFlightTimeMinutes = 30,
        int minBatteryPercent = 20,
        int minSignalLevel = 30,
        IEnumerable<GeoZone>? allowedZones = null,
        IEnumerable<GeoZone>? forbiddenZones = null)
    {
        if (maxAltitude <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxAltitude), "Максимальная высота должна быть больше нуля");

        if (maxFlightTimeMinutes <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxFlightTimeMinutes), "Максимальное время полёта должно быть больше нуля");

        if (minBatteryPercent < 0 || minBatteryPercent > 100)
            throw new ArgumentOutOfRangeException(nameof(minBatteryPercent), "Порог заряда должен быть от 0 до 100");

        if (minSignalLevel < 0 || minSignalLevel > 100)
            throw new ArgumentOutOfRangeException(nameof(minSignalLevel), "Порог сигнала должен быть от 0 до 100");

        MaxAltitude = maxAltitude;
        MaxFlightTimeMinutes = maxFlightTimeMinutes;
        MinBatteryPercent = minBatteryPercent;
        MinSignalLevel = minSignalLevel;

        AllowedZones = CopyZones(allowedZones, nameof(allowedZones));
        ForbiddenZones = CopyZones(forbiddenZones, nameof(forbiddenZones));
    }

    public string? CheckPoint(RoutePoint point)
    {
        if (point is null)
            throw new ArgumentNullException(nameof(point));

        if (point.Altitude < 0)
            return "Высота точки не может быть отрицательной";

        if (point.Altitude > MaxAltitude)
            return $"Высота {point.Altitude:F0} м превышает лимит {MaxAltitude:F0} м";

        GeoZone? forbidden = ForbiddenZones.FirstOrDefault(zone => zone.Contains(point));

        if (forbidden is not null)
            return $"Точка попадает в запрещённую зону «{forbidden.Name}»";

        if (AllowedZones.Count > 0 && !AllowedZones.Any(zone => zone.Contains(point)))
            return "Точка находится вне разрешённой зоны";

        return null;
    }

    public string? CheckMission(Mission mission, RoutePoint start, double speed)
    {
        if (mission is null)
            throw new ArgumentNullException(nameof(mission));

        if (start is null)
            throw new ArgumentNullException(nameof(start));

        if (speed <= 0)
            throw new ArgumentOutOfRangeException(nameof(speed), "Скорость должна быть больше нуля");

        foreach (RoutePoint point in mission.Points)
        {
            string? violation = CheckPoint(point);

            if (violation is not null)
                return violation;
        }

        double distance = 0;
        RoutePoint previous = start;

        foreach (RoutePoint point in mission.Points)
        {
            distance += previous.DistanceTo(point);
            previous = point;
        }

        distance += previous.DistanceTo(new RoutePoint(0, 0, 0));

        double minutes = distance / speed / 60.0;

        if (minutes > MaxFlightTimeMinutes)
            return $"Расчётное время полёта {minutes:F0} мин превышает лимит {MaxFlightTimeMinutes:F0} мин";

        return null;
    }

    private static IReadOnlyList<GeoZone> CopyZones(
        IEnumerable<GeoZone>? zones,
        string parameterName)
    {
        var result = zones?.ToList() ?? new List<GeoZone>();

        if (result.Any(zone => zone is null))
            throw new ArgumentException("Список зон не должен содержать null", parameterName);

        return result;
    }
}