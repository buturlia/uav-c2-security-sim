namespace Aeromonitoring.Domain;

public class Incident
{
    public DateTimeOffset OccurredAt { get; }
    public string DroneName { get; }
    public IncidentType Type { get; }
    public string Description { get; }

    public Incident(
        DateTimeOffset occurredAt,
        string droneName,
        IncidentType type,
        string description)
    {
        if (string.IsNullOrWhiteSpace(droneName))
            throw new ArgumentException("Имя дрона не может быть пустым", nameof(droneName));

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Описание инцидента не может быть пустым", nameof(description));

        OccurredAt = occurredAt;
        DroneName = droneName;
        Type = type;
        Description = description;
    }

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