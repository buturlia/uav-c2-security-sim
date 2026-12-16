using Aeromonitoring.Domain;

namespace Aeromonitoring.Application;

public interface IMissionRepository
{
    IReadOnlyList<Mission> GetAll();
    Mission? FindByName(string name);
    void Add(Mission mission);
    void Replace(string name, Mission mission);
    void Remove(string name);
}
