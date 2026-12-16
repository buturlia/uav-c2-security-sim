namespace Aeromonitoring.Application;

public class MissionFormatException : Exception
{
    public MissionFormatException(string message)
        : base(message)
    {
    }

    public MissionFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
