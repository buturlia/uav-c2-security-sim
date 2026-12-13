using Aeromonitoring.Domain;

namespace Aeromonitoring.Application;

public abstract class CommandValidatorBase : ICommandValidator
{
    private CommandValidatorBase? next;

    public CommandValidatorBase SetNext(CommandValidatorBase nextValidator)
    {
        if (nextValidator is null)
            throw new ArgumentNullException(nameof(nextValidator));

        next = nextValidator;
        return nextValidator;
    }

    public ValidationResult Validate(DroneCommand command)
    {
        ValidationResult result = Check(command);

        if (!result.IsValid)
            return result;

        if (next is null)
            return ValidationResult.Success();

        return next.Validate(command);
    }

    protected abstract ValidationResult Check(DroneCommand command);
}