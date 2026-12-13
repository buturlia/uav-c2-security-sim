using Aeromonitoring.Domain;

namespace Aeromonitoring.Application;

public interface ICommandSigner
{
    string Sign(DroneCommand command);
    bool Verify(DroneCommand command);
}