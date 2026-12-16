namespace Aeromonitoring.Domain;

public class Incident
{
    public DateTimeOffset OccurredAt { get; }
    public string DroneName { get; }
    public IncidentType Type { get; }
    public string Description { get; }
    public double? X { get; }
    public double? Y { get; }
    public bool HasPosition => X.HasValue && Y.HasValue;

    public Incident(
        DateTimeOffset occurredAt,
        string droneName,
        IncidentType type,
        string description,
        double? x = null,
        double? y = null)
    {
        if (string.IsNullOrWhiteSpace(droneName))
            throw new ArgumentException("Имя дрона не может быть пустым", nameof(droneName));

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Описание инцидента не может быть пустым", nameof(description));

        if (x.HasValue != y.HasValue)
            throw new ArgumentException("Координаты инцидента должны быть заданы парой X и Y");

        if (x.HasValue && (!double.IsFinite(x.Value) || !double.IsFinite(y!.Value)))
            throw new ArgumentException("Координаты инцидента должны быть конечными числами");

        OccurredAt = occurredAt;
        DroneName = droneName;
        Type = type;
        Description = description;
        X = x;
        Y = y;
    }

    public string DisplayTime => OccurredAt.ToLocalTime().ToString("HH:mm:ss");

    public string TypeName
    {
        get
        {
            return Type switch
            {
                IncidentType.CommunicationLoss => "потеря связи",
                IncidentType.Interference => "помехи",
                IncidentType.GpsSpoofing => "подмена GPS",
                IncidentType.LowBattery => "низкий заряд",
                IncidentType.CommandRejected => "команда отклонена",
                _ => Type.ToString()
            };
        }
    }

    public override string ToString()
    {
        return $"[{OccurredAt.ToLocalTime():HH:mm:ss}] {DroneName}: {TypeName} — {Description}";
    }
}
