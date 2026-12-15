namespace Aeromonitoring.Domain;

public class User
{
    public string Name { get; }
    public UserRole Role { get; }

    public bool CanControlFlight => Role == UserRole.Operator;
    public bool CanManageFleet => Role == UserRole.Admin;

    public User(string name, UserRole role)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Имя пользователя не может быть пустым", nameof(name));

        Name = name;
        Role = role;
    }
}