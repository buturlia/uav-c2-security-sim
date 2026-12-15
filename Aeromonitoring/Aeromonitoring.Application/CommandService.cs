using Aeromonitoring.Domain;

namespace Aeromonitoring.Application;

public class CommandService
{
    private readonly ICommandValidator validator;
    private readonly IJournal journal;
    private readonly SafetyPolicy policy;

    public CommandService(
        ICommandValidator validator,
        IJournal journal,
        SafetyPolicy policy)
    {
        if (validator is null)
            throw new ArgumentNullException(nameof(validator));

        if (journal is null)
            throw new ArgumentNullException(nameof(journal));

        if (policy is null)
            throw new ArgumentNullException(nameof(policy));

        this.validator = validator;
        this.journal = journal;
        this.policy = policy;
    }

    public ValidationResult Execute(User user, Drone drone, DroneCommand command)
    {
        if (user is null)
            throw new ArgumentNullException(nameof(user));

        if (drone is null)
            throw new ArgumentNullException(nameof(drone));

        if (command is null)
            throw new ArgumentNullException(nameof(command));

        ValidationResult result = validator.Validate(command);

        if (!result.IsValid)
            return Reject(drone, result.Error);

        if (!user.CanControlFlight)
            return Reject(drone, "Управлять полётом может только оператор");

        if (!drone.HasConnection)
            return Reject(drone, "Нет связи с дроном");

        if (!string.Equals(drone.Name, command.DroneName, StringComparison.Ordinal))
            return Reject(drone, "Команда адресована другому дрону");

        if ((command.Type == CommandType.Takeoff || command.Type == CommandType.FlyTo)
            && drone.Battery <= policy.MinBatteryPercent)
        {
            return Reject(
                drone,
                $"Заряд {drone.Battery}% не выше порога {policy.MinBatteryPercent}%");
        }

        if (command.Type == CommandType.FlyTo)
        {
            var target = new RoutePoint(command.X, command.Y, command.Altitude);
            string? violation = policy.CheckPoint(target);

            if (violation is not null)
                return Reject(drone, violation);
        }

        try
        {
            Apply(drone, command);
        }
        catch (InvalidOperationException ex)
        {
            result = ValidationResult.Fail(ex.Message);
            journal.Write($"{drone.Name}: команда {command.Type} не выполнена — {ex.Message}");
            return result;
        }

        return ValidationResult.Success();
    }

    private ValidationResult Reject(Drone drone, string error)
    {
        ValidationResult result = ValidationResult.Fail(error);
        journal.Write($"{drone.Name}: команда отклонена — {result.Error}");
        return result;
    }

    private void Apply(Drone drone, DroneCommand command)
    {
        switch (command.Type)
        {
            case CommandType.Takeoff:
                drone.StartFlight();
                journal.Write($"{drone.Name} взлетел. Заряд: {drone.Battery}%");
                break;

            case CommandType.Land:
                drone.Land();
                journal.Write($"{drone.Name} сел. Заряд: {drone.Battery}%");
                break;

            case CommandType.ReturnToBase:
                ReturnToBase(drone);
                break;

            case CommandType.FlyTo:
                FlyTo(drone, command);
                break;

            default:
                throw new InvalidOperationException($"Неизвестный тип команды: {command.Type}");
        }
    }

    private void FlyTo(Drone drone, DroneCommand command)
    {
        if (drone.State != DroneState.Flying)
            throw new InvalidOperationException("Лететь в точку можно только в полёте");

        var target = new RoutePoint(command.X, command.Y, command.Altitude);
        double distance = drone.Position.DistanceTo(target);
        int consumption = BatteryConsumption.Calculate(distance);

        if (drone.Battery < consumption)
            throw new InvalidOperationException(
                $"Недостаточно заряда: нужно {consumption}%, есть {drone.Battery}%");

        drone.SpendBattery(consumption);
        drone.MoveTo(target);

        journal.Write(
            $"{drone.Name} летит в точку ({target.X}, {target.Y}, высота {target.Altitude}). " +
            $"Участок {distance:F0} м, расход {consumption}%, заряд {drone.Battery}%");
    }

    private void ReturnToBase(Drone drone)
    {
        var basePoint = new RoutePoint(0, 0, 0);
        double distance = drone.Position.DistanceTo(basePoint);
        int consumption = BatteryConsumption.Calculate(distance);

        if (drone.Battery < consumption)
            throw new InvalidOperationException(
                $"Недостаточно заряда для возврата: нужно {consumption}%, есть {drone.Battery}%");

        drone.ReturnToBase();
        drone.SpendBattery(consumption);
        drone.MoveTo(basePoint);
        drone.Land();

        journal.Write(
            $"{drone.Name} вернулся на базу: {distance:F0} м, расход {consumption}%, заряд {drone.Battery}%");
    }
}