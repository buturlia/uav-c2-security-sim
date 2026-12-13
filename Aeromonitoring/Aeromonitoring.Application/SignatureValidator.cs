using Aeromonitoring.Domain;

namespace Aeromonitoring.Application;

public class SignatureValidator : CommandValidatorBase
{
    private readonly ICommandSigner signer;

    public SignatureValidator(ICommandSigner signer)
    {
        if (signer is null)
            throw new ArgumentNullException(nameof(signer));

        this.signer = signer;
    }

    protected override ValidationResult Check(DroneCommand command)
    {
        if (!signer.Verify(command))
            return ValidationResult.Fail("Неверная подпись команды");

        return ValidationResult.Success();
    }
}