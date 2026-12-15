namespace Aeromonitoring.Domain;

public class Drone
{
    public string Name { get; }
    public DroneType Type { get; }
    public int Battery { get; private set; }
    public DroneState State { get; private set; }
    public RoutePoint Position { get; private set; }
    public ChannelState Channel { get; private set; }
    public int SignalLevel { get; private set; }
    public bool HasConnection => Channel != ChannelState.Lost;

    public double Speed => Type switch
    {
        DroneType.Multirotor => 15,
        DroneType.FixedWing => 30,
        DroneType.Vtol => 25,
        _ => 15
    };

    public Drone(string name, DroneType type, int battery = 100)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Имя дрона не может быть пустым");

        if (battery < 0 || battery > 100)
            throw new ArgumentOutOfRangeException(nameof(battery), "Заряд должен быть от 0 до 100");

        Name = name;
        Type = type;
        Battery = battery;
        State = DroneState.OnBase;
        Position = new RoutePoint(0, 0, 0);
        Channel = ChannelState.Normal;
        SignalLevel = 100;
    }

    public void StartFlight()
    {
        if (State != DroneState.OnBase)
            throw new InvalidOperationException("Дрон может вылететь только с базы");

        if (Battery <= 0)
            throw new InvalidOperationException("Нельзя вылететь с пустым зарядом");

        State = DroneState.Flying;
    }

    public void ReturnToBase()
    {
        if (State != DroneState.Flying)
            throw new InvalidOperationException("Возврат возможен только из полёта");

        State = DroneState.Returning;
    }

    public void Land()
    {
        if (State != DroneState.Flying && State != DroneState.Returning)
            throw new InvalidOperationException("Посадка возможна только из полёта или возврата");

        State = DroneState.OnBase;
    }

    public void MoveTo(RoutePoint point)
    {
        if (point is null)
            throw new ArgumentNullException(nameof(point));

        if (State != DroneState.Flying && State != DroneState.Returning)
            throw new InvalidOperationException("Перемещение возможно только в полёте или при возврате");

        Position = point;
    }

    public void SetChannel(ChannelState state, int signalLevel)
    {
        if (signalLevel < 0 || signalLevel > 100)
            throw new ArgumentOutOfRangeException(
                nameof(signalLevel),
                "Уровень сигнала должен быть от 0 до 100");

        Channel = state;
        SignalLevel = signalLevel;
    }

    public void SpendBattery(int amount)
    {
        if (amount < 0)
            throw new ArgumentException("Расход не может быть отрицательным");

        Battery -= amount;

        if (Battery < 0)
            Battery = 0;
    }

    public void Charge(int amount)
    {
        if (amount < 0)
            throw new ArgumentException("Заряд не может быть отрицательным");

        Battery += amount;

        if (Battery > 100)
            Battery = 100;
    }
}