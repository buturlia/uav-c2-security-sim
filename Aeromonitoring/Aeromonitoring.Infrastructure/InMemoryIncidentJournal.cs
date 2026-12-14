using Aeromonitoring.Application;
using Aeromonitoring.Domain;

namespace Aeromonitoring.Infrastructure;

public class InMemoryIncidentJournal : IIncidentJournal
{
    private readonly List<Incident> incidents = new();
    private readonly IJournal journal;

    public InMemoryIncidentJournal(IJournal journal)
    {
        this.journal = journal ?? throw new ArgumentNullException(nameof(journal));
    }

    public IReadOnlyList<Incident> All => incidents;

    public void Record(Incident incident)
    {
        if (incident is null)
            throw new ArgumentNullException(nameof(incident));

        incidents.Add(incident);
        journal.Write($"ИНЦИДЕНТ {incident}");
    }
}