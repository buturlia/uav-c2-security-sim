using Aeromonitoring.Domain;

namespace Aeromonitoring.Application;

public interface IIncidentJournal
{
    IReadOnlyList<Incident> All { get; }
    void Record(Incident incident);
}