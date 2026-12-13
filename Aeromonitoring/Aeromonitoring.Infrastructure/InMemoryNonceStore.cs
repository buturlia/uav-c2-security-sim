using Aeromonitoring.Application;

namespace Aeromonitoring.Infrastructure;

public class InMemoryNonceStore : INonceStore
{
    private readonly Dictionary<string, long> expiresAt = new();
    private readonly long retentionSeconds;

    public InMemoryNonceStore(TimeSpan retention)
    {
        if (retention <= TimeSpan.Zero)
            throw new ArgumentException("Время хранения nonce должно быть больше нуля", nameof(retention));

        retentionSeconds = (long)Math.Ceiling(retention.TotalSeconds);
    }

    public bool TryUse(string nonce)
    {
        if (string.IsNullOrWhiteSpace(nonce))
            throw new ArgumentException("Nonce не может быть пустым", nameof(nonce));

        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        RemoveExpired(now);

        if (expiresAt.ContainsKey(nonce))
            return false;

        expiresAt[nonce] = now + retentionSeconds;
        return true;
    }

    private void RemoveExpired(long now)
    {
        if (expiresAt.Count == 0)
            return;

        var expired = new List<string>();

        foreach (var pair in expiresAt)
        {
            if (pair.Value <= now)
                expired.Add(pair.Key);
        }

        foreach (string nonce in expired)
            expiresAt.Remove(nonce);
    }
}