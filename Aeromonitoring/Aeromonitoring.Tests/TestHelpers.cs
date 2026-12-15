using Aeromonitoring.Application;
using Aeromonitoring.Domain;

namespace Aeromonitoring.Tests;

internal sealed class ListJournal : IJournal
{
    public List<string> Messages { get; } = new();

    public void Write(string message)
    {
        Messages.Add(message);
    }
}

internal sealed class ListIncidentJournal : IIncidentJournal
{
    private readonly List<Incident> incidents = new();

    public IReadOnlyList<Incident> All => incidents;

    public void Record(Incident incident)
    {
        incidents.Add(incident);
    }
}

internal sealed class FixedRandom : Random
{
    private readonly int value;

    public FixedRandom(int value)
    {
        this.value = value;
    }

    public override int Next(int maxValue)
    {
        return value % maxValue;
    }

    public override int Next(int minValue, int maxValue)
    {
        return minValue + value % (maxValue - minValue);
    }
}

internal sealed class FixedTimeProvider : TimeProvider
{
    private readonly DateTimeOffset now;

    public FixedTimeProvider(DateTimeOffset now)
    {
        this.now = now;
    }

    public override DateTimeOffset GetUtcNow()
    {
        return now;
    }
}

internal static class TestCommands
{
    public static DroneCommand Signed(
        ICommandSigner signer,
        CommandType type,
        string droneName,
        long? timestamp = null,
        string? nonce = null,
        double x = 0,
        double y = 0,
        double altitude = 0)
    {
        var unsigned = new DroneCommand(
            type,
            droneName,
            x,
            y,
            altitude,
            timestamp ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            nonce ?? Guid.NewGuid().ToString("N"),
            "");

        return unsigned.WithSignature(signer.Sign(unsigned));
    }
}