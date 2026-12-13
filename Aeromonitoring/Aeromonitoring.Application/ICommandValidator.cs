using Aeromonitoring.Domain;

namespace Aeromonitoring.Application;

public interface ICommandValidator
{
    ValidationResult Validate(DroneCommand command);
}