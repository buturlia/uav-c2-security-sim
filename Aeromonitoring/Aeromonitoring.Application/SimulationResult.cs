using Aeromonitoring.Domain;

namespace Aeromonitoring.Application;

public class SimulationResult
{
    public string Message { get; }
    public Incident? Incident { get; }

    public SimulationResult(string message, Incident? incident = null)
    {
        if (string.IsNullOrWhiteSpace(message))
            throw new ArgumentException("Сообщение не может быть пустым", nameof(message));

        Message = message;
        Incident = incident;
    }
}