namespace Aeromonitoring.Domain;

public class Drone
{
    private double batteryLevel;

    public string Name { get; }
    public DroneType Type { get; }
    public PayloadType Payload { get; }
    public int Battery => (int)Math.Round(batteryLevel, MidpointRounding.AwayFromZero);
    public double BatteryLevel => batteryLevel;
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

    public Drone(string name, DroneType type, int battery = 100, PayloadType payload = PayloadType.Camera)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Имя дрона не может быть пустым");

        if (battery < 0 || battery > 100)
            throw new ArgumentOutOfRangeException(nameof(battery), "Заряд должен быть от 0 до 100");

        Name = name;
        Type = type;
        Payload = payload;
        batteryLevel = battery;
        State = DroneState.OnBase;
        Position = new RoutePoint(0, 0, 0);
        Channel = ChannelState.Normal;
        SignalLevel = 100;
    }

    public void StartFlight()
    {
        if (State != DroneState.OnBase && State != DroneState.Charging)
            throw new InvalidOperationException("Дрон может вылететь только с базы или с зарядки");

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

        Position = new RoutePoint(0, 0, 0);
        State = DroneState.OnBase;
    }

    public void StartCharging()
    {
        if (State != DroneState.OnBase)
            throw new InvalidOperationException("Зарядка возможна только на базе");

        if (batteryLevel >= 100 - 1e-9)
            throw new InvalidOperationException("Батарея уже полностью заряжена");

        State = DroneState.Charging;
    }

    public void CompleteCharging()
    {
        if (State != DroneState.Charging)
            throw new InvalidOperationException("Завершить зарядку можно только во время зарядки");

        batteryLevel = 100;
        State = DroneState.OnBase;
    }

    public void Fail()
    {
        if (State != DroneState.Flying && State != DroneState.Returning)
            throw new InvalidOperationException("Отказ возможен только в полёте или при возврате");

        State = DroneState.Failed;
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

    public void SpendBattery(double amount)
    {
        if (double.IsNaN(amount) || double.IsInfinity(amount) || amount < 0)
            throw new ArgumentException("Расход не может быть отрицательным");

        batteryLevel = Math.Max(0, batteryLevel - amount);
    }

    public void Charge(double amount)
    {
        if (double.IsNaN(amount) || double.IsInfinity(amount) || amount < 0)
            throw new ArgumentException("Заряд не может быть отрицательным");

        batteryLevel = Math.Min(100, batteryLevel + amount);
    }
}
