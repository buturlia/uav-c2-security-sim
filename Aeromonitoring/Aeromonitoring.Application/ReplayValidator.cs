using Aeromonitoring.Domain;

namespace Aeromonitoring.Application;

public class ReplayValidator : CommandValidatorBase
{
    private readonly INonceStore nonceStore;

    public ReplayValidator(INonceStore nonceStore)
    {
        if (nonceStore is null)
            throw new ArgumentNullException(nameof(nonceStore));

        this.nonceStore = nonceStore;
    }

    protected override ValidationResult Check(DroneCommand command)
    {
        if (!nonceStore.TryUse(command.Nonce))
            return ValidationResult.Fail("Команда уже использована (повтор)");

        return ValidationResult.Success();
    }
}