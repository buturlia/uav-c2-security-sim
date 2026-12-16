namespace Aeromonitoring.Application;

public class SimulationTickResult
{
    public static SimulationTickResult Empty { get; } = new(TimeSpan.Zero);

    public TimeSpan SimulatedElapsed { get; }
    public IReadOnlyList<string> Messages { get; }
    public bool HasAlerts { get; }

    public SimulationTickResult(
        TimeSpan simulatedElapsed,
        IReadOnlyList<string>? messages = null,
        bool hasAlerts = false)
    {
        SimulatedElapsed = simulatedElapsed;
        Messages = messages ?? Array.Empty<string>();
        HasAlerts = hasAlerts;
    }
}
