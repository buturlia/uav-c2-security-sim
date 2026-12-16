using Aeromonitoring.Domain;

namespace Aeromonitoring.Application;

public interface IMissionSerializer
{
    string Serialize(Mission mission);
    Mission Deserialize(string json);
}
