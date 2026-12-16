using Aeromonitoring.Domain;

namespace Aeromonitoring.Wpf;

public class PriorityOption
{
    public MissionPriority Value { get; }
    public string Title { get; }

    public PriorityOption(MissionPriority value, string title)
    {
        Value = value;
        Title = title;
    }

    public override string ToString()
    {
        return Title;
    }
}
