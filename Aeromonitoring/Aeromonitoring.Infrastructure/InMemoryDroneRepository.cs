using Aeromonitoring.Application;
using Aeromonitoring.Domain;

namespace Aeromonitoring.Infrastructure;

public class InMemoryDroneRepository : IDroneRepository
{
    private readonly List<Drone> drones;

    public InMemoryDroneRepository(IEnumerable<Drone> drones)
    {
        if (drones is null)
            throw new ArgumentNullException(nameof(drones));

        this.drones = new List<Drone>(drones);
    }

    public IReadOnlyList<Drone> GetAll()
    {
        return drones;
    }

    public Drone? FindByName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Имя дрона не может быть пустым", nameof(name));

        foreach (Drone drone in drones)
        {
            if (string.Equals(drone.Name, name, StringComparison.Ordinal))
                return drone;
        }

        return null;
    }
}
