using Aeromonitoring.Domain;

namespace Aeromonitoring.Application;

public class CommandService
{
    private readonly ICommandValidator validator;
    private readonly IJournal journal;

    public CommandService(ICommandValidator validator, IJournal journal)
    {
        if (validator is null)
            throw new ArgumentNullException(nameof(validator));

        if (journal is null)
            throw new ArgumentNullException(nameof(journal));

        this.validator = validator;
        this.journal = journal;
    }

    public ValidationResult Execute(Drone drone, DroneCommand command)
    {
        if (drone is null)
            throw new ArgumentNullException(nameof(drone));

        if (command is null)
            throw new ArgumentNullException(nameof(command));

        ValidationResult result = validator.Validate(command);

        if (!result.IsValid)
        {
            journal.Write($"{drone.Name}: команда отклонена — {result.Error}");
            return result;
        }

        if (!drone.HasConnection)
        {
            result = ValidationResult.Fail("Нет связи с дроном");
            journal.Write($"{drone.Name}: команда отклонена — {result.Error}");
            return result;
        }

        if (!string.Equals(drone.Name, command.DroneName, StringComparison.Ordinal))
        {
            result = ValidationResult.Fail("Команда адресована другому дрону");
            journal.Write($"{drone.Name}: команда отклонена — {result.Error}");
            return result;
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