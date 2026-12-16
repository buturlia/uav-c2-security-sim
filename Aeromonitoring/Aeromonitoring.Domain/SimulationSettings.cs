namespace Aeromonitoring.Domain;

public class SimulationSettings
{
    public const double DefaultTimeMultiplier = 720;
    public const double DefaultChargingRatePerMinute = 2.0;
    public const double DefaultIncidentIntensityPerHour = 1.0;

    public double TimeMultiplier { get; private set; }
    public double ChargingRatePerMinute { get; private set; }
    public double IncidentIntensityPerHour { get; private set; }

    public SimulationSettings(
        double timeMultiplier = DefaultTimeMultiplier,
        double chargingRatePerMinute = DefaultChargingRatePerMinute,
        double incidentIntensityPerHour = DefaultIncidentIntensityPerHour)
    {
        TimeMultiplier = DefaultTimeMultiplier;
        ChargingRatePerMinute = DefaultChargingRatePerMinute;
        IncidentIntensityPerHour = DefaultIncidentIntensityPerHour;

        SetTimeMultiplier(timeMultiplier);
        SetChargingRatePerMinute(chargingRatePerMinute);
        SetIncidentIntensityPerHour(incidentIntensityPerHour);
    }

    public void SetTimeMultiplier(double value)
    {
        if (!double.IsFinite(value) || value <= 0 || value > 86400)
            throw new ArgumentOutOfRangeException(
                nameof(value),
                "Множитель времени должен быть больше 0 и не больше 86400");

        TimeMultiplier = value;
    }

    public void SetChargingRatePerMinute(double value)
    {
        if (!double.IsFinite(value) || value <= 0 || value > 100)
            throw new ArgumentOutOfRangeException(
                nameof(value),
                "Скорость зарядки должна быть больше 0 и не больше 100 %/мин");

        ChargingRatePerMinute = value;
    }

    public void SetIncidentIntensityPerHour(double value)
    {
        if (!double.IsFinite(value) || value < 0 || value > 120)
            throw new ArgumentOutOfRangeException(
                nameof(value),
                "Интенсивность инцидентов должна быть от 0 до 120 в час");

        IncidentIntensityPerHour = value;
    }
}
