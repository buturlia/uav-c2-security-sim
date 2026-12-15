using Aeromonitoring.Domain;
using Aeromonitoring.Infrastructure;

namespace Aeromonitoring.Tests;

public class InMemoryIncidentJournalTests
{
    [Fact]
    public void Record_StoresIncidentAndWritesToJournal()
    {
        var journal = new ListJournal();
        var incidentJournal = new InMemoryIncidentJournal(journal);
        var incident = new Incident(
            DateTimeOffset.UtcNow,
            "Дрон-1",
            IncidentType.CommunicationLoss,
            "связь потеряна");

        incidentJournal.Record(incident);

        Assert.Single(incidentJournal.All);
        Assert.Same(incident, incidentJournal.All[0]);
        Assert.Single(journal.Messages);
        Assert.Contains("ИНЦИДЕНТ", journal.Messages[0]);
    }

    [Fact]
    public void Record_Null_Throws()
    {
        var incidentJournal = new InMemoryIncidentJournal(new ListJournal());

        Assert.Throws<ArgumentNullException>(
            () => incidentJournal.Record(null!));
    }
}