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
    }

    public IReadOnlyList<Mission> GetAll()
    {
        return missions;
    }

    public Mission? FindByName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Название миссии не может быть пустым", nameof(name));

        foreach (Mission mission in missions)
        {
            if (string.Equals(mission.Name, name, StringComparison.Ordinal))
                return mission;
        }

        return null;
    }
}
