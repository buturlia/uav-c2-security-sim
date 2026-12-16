using Aeromonitoring.Domain;
using Aeromonitoring.Infrastructure;

namespace Aeromonitoring.Tests;

public class InMemoryMissionRepositoryTests
{
    [Fact]
    public void Constructor_NullList_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new InMemoryMissionRepository(null!));
    }

    [Fact]
    public void Constructor_NullElement_Throws()
    {
        Assert.Throws<ArgumentException>(
            () => new InMemoryMissionRepository(new Mission[] { null! }));
    }

    [Fact]
    public void Constructor_DuplicateNames_Throws()
    {
        Assert.Throws<ArgumentException>(
            () => new InMemoryMissionRepository(
                new[] { new Mission("Дубль"), new Mission("Дубль") }));
    }

    [Fact]
    public void Add_NewMission_AddsToRepository()
    {
        var repository = new InMemoryMissionRepository(Array.Empty<Mission>());
        var mission = new Mission("Новое задание");

        repository.Add(mission);

        Assert.Single(repository.GetAll());
        Assert.Same(mission, repository.FindByName("Новое задание"));
    }

    [Fact]
    public void Add_Null_Throws()
    {
        var repository = new InMemoryMissionRepository(Array.Empty<Mission>());

        Assert.Throws<ArgumentNullException>(() => repository.Add(null!));
    }

    [Fact]
    public void Add_DuplicateName_Throws()
    {
        var repository = new InMemoryMissionRepository(new[] { new Mission("Облёт") });

        var exception = Assert.Throws<InvalidOperationException>(
            () => repository.Add(new Mission("Облёт")));

        Assert.Contains("уже существует", exception.Message);
        Assert.Single(repository.GetAll());
    }

    [Fact]
    public void FindByName_Missing_ReturnsNull()
    {
        var repository = new InMemoryMissionRepository(new[] { new Mission("Облёт") });

        Assert.Null(repository.FindByName("Другое"));
    }

    [Fact]
    public void FindByName_Empty_Throws()
    {
        var repository = new InMemoryMissionRepository(Array.Empty<Mission>());

        Assert.Throws<ArgumentException>(() => repository.FindByName(" "));
    }

    [Fact]
    public void Replace_ExistingMission_ReplacesInPlace()
    {
        var repository = new InMemoryMissionRepository(
            new[] { new Mission("Первое"), new Mission("Второе"), new Mission("Третье") });
        var updated = new Mission("Второе", priority: MissionPriority.High);
        updated.AddPoint(new RoutePoint(10, 20, 30));

        repository.Replace("Второе", updated);

        Assert.Equal(3, repository.GetAll().Count);
        Assert.Same(updated, repository.GetAll()[1]);
        Assert.Same(updated, repository.FindByName("Второе"));
        Assert.Equal(MissionPriority.High, repository.FindByName("Второе")!.Priority);
    }

    [Fact]
    public void Replace_Rename_KeepsPositionAndOldNameDisappears()
    {
        var repository = new InMemoryMissionRepository(
            new[] { new Mission("Первое"), new Mission("Второе") });
        var renamed = new Mission("Новое имя");

        repository.Replace("Второе", renamed);

        Assert.Null(repository.FindByName("Второе"));
        Assert.Same(renamed, repository.GetAll()[1]);
    }

    [Fact]
    public void Replace_ToExistingOtherName_Throws()
    {
        var repository = new InMemoryMissionRepository(
            new[] { new Mission("Первое"), new Mission("Второе") });

        var exception = Assert.Throws<InvalidOperationException>(
            () => repository.Replace("Второе", new Mission("Первое")));

        Assert.Contains("уже существует", exception.Message);
        Assert.Equal("Второе", repository.GetAll()[1].Name);
    }

    [Fact]
    public void Replace_Missing_Throws()
    {
        var repository = new InMemoryMissionRepository(new[] { new Mission("Первое") });

        var exception = Assert.Throws<InvalidOperationException>(
            () => repository.Replace("Нет такого", new Mission("Новое")));

        Assert.Contains("не найдено", exception.Message);
    }

    [Fact]
    public void Replace_NullOrEmptyName_Throws()
    {
        var repository = new InMemoryMissionRepository(new[] { new Mission("Первое") });

        Assert.Throws<ArgumentException>(() => repository.Replace(" ", new Mission("Новое")));
        Assert.Throws<ArgumentNullException>(() => repository.Replace("Первое", null!));
    }

    [Fact]
    public void Remove_Existing_RemovesMission()
    {
        var repository = new InMemoryMissionRepository(
            new[] { new Mission("Первое"), new Mission("Второе") });

        repository.Remove("Первое");

        Assert.Single(repository.GetAll());
        Assert.Null(repository.FindByName("Первое"));
    }

    [Fact]
    public void Remove_MissingOrEmpty_Throws()
    {
        var repository = new InMemoryMissionRepository(new[] { new Mission("Первое") });

        Assert.Throws<InvalidOperationException>(() => repository.Remove("Второе"));
        Assert.Throws<ArgumentException>(() => repository.Remove(" "));
    }
}
