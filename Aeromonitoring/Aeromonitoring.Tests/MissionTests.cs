using Aeromonitoring.Domain;

namespace Aeromonitoring.Tests;

public class MissionTests
{
    [Fact]
    public void Constructor_WithNameOnly_SetsNormalPriorityAndCurrentTime()
    {
        DateTimeOffset before = DateTimeOffset.Now.AddSeconds(-2);
        var mission = new Mission("  Облёт ЛЭП  ");
        DateTimeOffset after = DateTimeOffset.Now.AddSeconds(2);

        Assert.Equal("Облёт ЛЭП", mission.Name);
        Assert.Equal(MissionPriority.Normal, mission.Priority);
        Assert.InRange(mission.DepartureTime, before, after);
        Assert.Empty(mission.Points);
    }

    [Fact]
    public void Constructor_WithDepartureTimeAndPriority_StoresValues()
    {
        var departure = new DateTimeOffset(2026, 12, 20, 9, 30, 0, TimeSpan.FromHours(3));

        var mission = new Mission("Осмотр моста", departure, MissionPriority.High);

        Assert.Equal(departure, mission.DepartureTime);
        Assert.Equal(MissionPriority.High, mission.Priority);
    }

    [Fact]
    public void Constructor_EmptyName_Throws()
    {
        Assert.Throws<ArgumentException>(() => new Mission("   "));
    }

    [Fact]
    public void Constructor_UnknownPriority_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new Mission("Задание", priority: (MissionPriority)99));
    }

    [Fact]
    public void Rename_TrimsName()
    {
        var mission = new Mission("Старое");

        mission.Rename("  Новое  ");

        Assert.Equal("Новое", mission.Name);
    }

    [Fact]
    public void Rename_Empty_ThrowsAndKeepsName()
    {
        var mission = new Mission("Старое");

        Assert.Throws<ArgumentException>(() => mission.Rename(" "));
        Assert.Equal("Старое", mission.Name);
    }

    [Fact]
    public void SetDepartureTime_Default_Throws()
    {
        var mission = new Mission("Задание");

        Assert.Throws<ArgumentException>(() => mission.SetDepartureTime(default));
    }

    [Fact]
    public void SetDepartureTime_ValidValue_UpdatesTime()
    {
        var mission = new Mission("Задание");
        var departure = new DateTimeOffset(2026, 12, 21, 8, 0, 0, TimeSpan.FromHours(3));

        mission.SetDepartureTime(departure);

        Assert.Equal(departure, mission.DepartureTime);
    }

    [Fact]
    public void SetPriority_ValidAndInvalidValues()
    {
        var mission = new Mission("Задание");

        mission.SetPriority(MissionPriority.Low);
        Assert.Equal(MissionPriority.Low, mission.Priority);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => mission.SetPriority((MissionPriority)0));
    }

    [Fact]
    public void AddPoint_Null_Throws()
    {
        var mission = new Mission("Задание");

        Assert.Throws<ArgumentNullException>(() => mission.AddPoint(null!));
    }

    [Fact]
    public void PointMethods_AddReplaceRemove()
    {
        var mission = new Mission("Задание");
        var first = new RoutePoint(10, 20, 30);
        var second = new RoutePoint(40, 50, 60);
        var replacement = new RoutePoint(70, 80, 90);

        mission.AddPoint(first);
        mission.AddPoint(second);
        mission.ReplacePoint(1, replacement);

        Assert.Equal(2, mission.Points.Count);
        Assert.Same(first, mission.Points[0]);
        Assert.Same(replacement, mission.Points[1]);

        mission.RemovePointAt(0);

        Assert.Single(mission.Points);
        Assert.Same(replacement, mission.Points[0]);
    }

    [Fact]
    public void PointMethods_InvalidIndexOrNull_Throw()
    {
        var mission = new Mission("Задание");
        mission.AddPoint(new RoutePoint(10, 20, 30));

        Assert.Throws<ArgumentOutOfRangeException>(() => mission.RemovePointAt(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => mission.RemovePointAt(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => mission.ReplacePoint(5, new RoutePoint(1, 1, 1)));
        Assert.Throws<ArgumentNullException>(() => mission.ReplacePoint(0, null!));
    }
}
