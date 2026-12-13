namespace Aeromonitoring.Application;

public class ValidationResult
{
    public bool IsValid { get; }
    public string Error { get; }

    private ValidationResult(bool isValid, string error)
    {
        IsValid = isValid;
        Error = error;
    }

    public static ValidationResult Success()
    {
        return new ValidationResult(true, "");
    }

    public static ValidationResult Fail(string error)
    {
        if (string.IsNullOrWhiteSpace(error))
            throw new ArgumentException("Причина отказа не может быть пустой", nameof(error));

        return new ValidationResult(false, error);
    }
}