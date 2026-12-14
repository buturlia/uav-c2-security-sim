using Aeromonitoring.Domain;

namespace Aeromonitoring.Application;

public interface IMissionRepository
{
    IReadOnlyList<Mission> GetAll();
    Mission? FindByName(string name);
}
