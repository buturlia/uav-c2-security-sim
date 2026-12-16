using Aeromonitoring.Application;
using Aeromonitoring.Domain;

namespace Aeromonitoring.Infrastructure;

public class InMemoryMissionRepository : IMissionRepository
{
    private readonly List<Mission> missions;

    public InMemoryMissionRepository(IEnumerable<Mission> missions)
    {
        if (missions is null)
            throw new ArgumentNullException(nameof(missions));

        this.missions = new List<Mission>(missions);

        if (this.missions.Any(mission => mission is null))
            throw new ArgumentException("Список заданий не должен содержать null", nameof(missions));

        for (int i = 0; i < this.missions.Count; i++)
        {
            for (int j = i + 1; j < this.missions.Count; j++)
            {
                if (string.Equals(this.missions[i].Name, this.missions[j].Name, StringComparison.Ordinal))
                    throw new ArgumentException(
                        $"Задания с названием «{this.missions[i].Name}» дублируются",
                        nameof(missions));
            }
        }
    }

    public IReadOnlyList<Mission> GetAll()
    {
        return missions;
    }

    public Mission? FindByName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Название миссии не может быть пустым", nameof(name));

        int index = IndexOf(name);
        return index >= 0 ? missions[index] : null;
    }

    public void Add(Mission mission)
    {
        if (mission is null)
            throw new ArgumentNullException(nameof(mission));

        if (IndexOf(mission.Name) >= 0)
            throw new InvalidOperationException($"Задание с названием «{mission.Name}» уже существует");

        missions.Add(mission);
    }

    public void Replace(string name, Mission mission)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Название миссии не может быть пустым", nameof(name));

        if (mission is null)
            throw new ArgumentNullException(nameof(mission));

        int index = IndexOf(name);

        if (index < 0)
            throw new InvalidOperationException($"Задание «{name}» не найдено");

        int duplicateIndex = IndexOf(mission.Name);

        if (duplicateIndex >= 0 && duplicateIndex != index)
            throw new InvalidOperationException($"Задание с названием «{mission.Name}» уже существует");

        missions[index] = mission;
    }

    public void Remove(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Название миссии не может быть пустым", nameof(name));

        int index = IndexOf(name);

        if (index < 0)
            throw new InvalidOperationException($"Задание «{name}» не найдено");

        missions.RemoveAt(index);
    }

    private int IndexOf(string name)
    {
        for (int i = 0; i < missions.Count; i++)
        {
            if (string.Equals(missions[i].Name, name, StringComparison.Ordinal))
                return i;
        }

        return -1;
    }
}
