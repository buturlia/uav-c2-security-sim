using Aeromonitoring.Domain;

namespace Aeromonitoring.Application;

public interface IDroneRepository
{
    IReadOnlyList<Drone> GetAll();
    Drone? FindByName(string name);
}
