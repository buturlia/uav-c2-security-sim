using Aeromonitoring.Domain;

namespace Aeromonitoring.Application;

public class SimulationClock : TimeProvider
{
    private DateTimeOffset now;
    private bool isPaused;

    public SimulationClock(
        DateTimeOffset? startTime = null,
        double timeMultiplier = SimulationSettings.DefaultTimeMultiplier)
    {
        now = (startTime ?? DateTimeOffset.UtcNow).ToUniversalTime();
        SetTimeMultiplier(timeMultiplier);
    }

    public double TimeMultiplier { get; private set; }

    public bool IsPaused => isPaused;

    public DateTimeOffset Now => now;

    public override DateTimeOffset GetUtcNow()
    {
        return now;
    }

    public TimeSpan Advance(TimeSpan realElapsed)
    {
        if (realElapsed < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(realElapsed), "Время не может быть отрицательным");

        if (isPaused || realElapsed == TimeSpan.Zero)
            return TimeSpan.Zero;

        double ticks = realElapsed.Ticks * TimeMultiplier;
        double rounded = Math.Round(ticks, MidpointRounding.AwayFromZero);

        if (rounded >= TimeSpan.MaxValue.Ticks)
            throw new InvalidOperationException("Слишком большой шаг симуляции");

        var simulated = TimeSpan.FromTicks((long)rounded);
        now = now.Add(simulated);
        return simulated;
    }

    public void SetTimeMultiplier(double multiplier)
    {
        if (!double.IsFinite(multiplier) || multiplier <= 0 || multiplier > 86400)
            throw new ArgumentOutOfRangeException(
                nameof(multiplier),
                "Множитель времени должен быть больше 0 и не больше 86400");

        TimeMultiplier = multiplier;
    }

    public void Pause()
    {
        isPaused = true;
    }

    public void Resume()
    {
        isPaused = false;
    }
}
