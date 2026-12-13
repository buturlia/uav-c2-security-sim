using Aeromonitoring.Application;

namespace Aeromonitoring.Infrastructure;

public class ConsoleJournal : IJournal
{
    public void Write(string message)
    {
        Console.WriteLine(message);
    }
}