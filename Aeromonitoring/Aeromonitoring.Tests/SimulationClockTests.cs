using Aeromonitoring.Application;

namespace Aeromonitoring.Tests;

public class SimulationClockTests
{
    private static readonly DateTimeOffset Start =
        new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void DefaultMultiplier_IsSevenHundredTwenty()
    {
        var clock = new SimulationClock(Start);

        Assert.Equal(720, clock.TimeMultiplier);
    }

    [Fact]
    public void Advance_ScalesRealTimeByMultiplier()
    {
        var clock = new SimulationClock(Start, 720);

        TimeSpan simulated = clock.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(TimeSpan.FromHours(1), simulated);
        Assert.Equal(Start.AddHours(1), clock.GetUtcNow());
    }

    [Fact]
    public void Advance_WhenPaused_DoesNotMoveClock()
    {
        var clock = new SimulationClock(Start, 60);
        clock.Pause();

        TimeSpan simulated = clock.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(TimeSpan.Zero, simulated);
        Assert.Equal(Start, clock.GetUtcNow());
        Assert.True(clock.IsPaused);
    }

    [Fact]
    public void Resume_ContinuesFromPausedTime()
    {
        var clock = new SimulationClock(Start, 60);
        clock.Advance(TimeSpan.FromSeconds(1));
        clock.Pause();
        clock.Advance(TimeSpan.FromSeconds(5));
        clock.Resume();

        TimeSpan simulated = clock.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal(TimeSpan.FromMinutes(2), simulated);
        Assert.Equal(Start.AddMinutes(3), clock.GetUtcNow());
        Assert.False(clock.IsPaused);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(90000)]
    public void SetTimeMultiplier_OutOfRange_Throws(double multiplier)
    {
        var clock = new SimulationClock(Start);

        Assert.Throws<ArgumentOutOfRangeException>(() => clock.SetTimeMultiplier(multiplier));
    }

    [Fact]
    public void Advance_NegativeElapsed_Throws()
    {
        var clock = new SimulationClock(Start);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => clock.Advance(TimeSpan.FromSeconds(-1)));
    }
}
