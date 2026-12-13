using Aeromonitoring.Domain;

namespace Aeromonitoring.Application;

public class FreshnessValidator : CommandValidatorBase
{
    private const long AllowedFutureSkewSeconds = 5;

    private readonly TimeSpan maxAge;

    public FreshnessValidator(TimeSpan maxAge)
    {
        if (maxAge <= TimeSpan.Zero)
            throw new ArgumentException("Допустимый возраст команды должен быть больше нуля", nameof(maxAge));

        this.maxAge = maxAge;
    }

    protected override ValidationResult Check(DroneCommand command)
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        long age = now - command.Timestamp;

        if (age < -AllowedFutureSkewSeconds)
            return ValidationResult.Fail("Метка времени команды из будущего");

        if (age > maxAge.TotalSeconds)
            return ValidationResult.Fail(
                $"Команда устарела: возраст {age} с, допустимо {maxAge.TotalSeconds:F0} с");

        return ValidationResult.Success();
    }
}