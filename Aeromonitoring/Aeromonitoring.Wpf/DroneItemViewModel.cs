using Aeromonitoring.Domain;

namespace Aeromonitoring.Wpf;

public class DroneItemViewModel : ObservableObject
{
    public Drone Drone { get; }

    public DroneItemViewModel(Drone drone)
    {
        Drone = drone ?? throw new ArgumentNullException(nameof(drone));
    }

    public string Name => Drone.Name;

    public string TypeName => Drone.Type switch
    {
        DroneType.Multirotor => "Мультикоптер",
        DroneType.FixedWing => "Самолёт",
        DroneType.Vtol => "Вертолётоплан",
        _ => Drone.Type.ToString()
    };

    public string StateName => Drone.State switch
    {
        DroneState.OnBase => "На базе",
        DroneState.Flying => "В воздухе",
        DroneState.Returning => "Возврат",
        DroneState.Charging => "Зарядка",
        DroneState.Failed => "Отказ",
        _ => Drone.State.ToString()
    };

    public string StateColor => Drone.State switch
    {
        DroneState.OnBase => "#54D68B",
        DroneState.Flying => "#4CC2FF",
        DroneState.Returning => "#FFC857",
        DroneState.Charging => "#79E0E8",
        DroneState.Failed => "#FF6B6B",
        _ => "#8FA6C0"
    };

    public string BatteryText => $"{Drone.Battery}%";

    public string BatteryColor => Drone.Battery switch
    {
        <= 20 => "#FF6B6B",
        <= 40 => "#FFC857",
        _ => "#54D68B"
    };

    public string ChannelName => Drone.Channel switch
    {
        ChannelState.Normal => "Норма",
        ChannelState.Interference => "Помехи",
        ChannelState.Lost => "Нет связи",
        _ => Drone.Channel.ToString()
    };

    public string ChannelColor => Drone.Channel switch
    {
        ChannelState.Normal => "#54D68B",
        ChannelState.Interference => "#FFC857",
        ChannelState.Lost => "#FF6B6B",
        _ => "#8FA6C0"
    };

    public string SignalText => $"{Drone.SignalLevel}%";

    public string PositionText =>
        $"X {Drone.Position.X:F0} · Y {Drone.Position.Y:F0} · H {Drone.Position.Altitude:F0} м";

    public string SpeedText => $"{Drone.Speed:F0} м/с";

    public string Subtitle => $"{TypeName} · {StateName}";

    public void Refresh()
    {
        OnPropertyChanged(string.Empty);
    }
}
