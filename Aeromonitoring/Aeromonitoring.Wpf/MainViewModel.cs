using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Threading;
using Aeromonitoring.Application;
using Aeromonitoring.Domain;

namespace Aeromonitoring.Wpf;

public class MainViewModel : ObservableObject, IDisposable
{
    private const string GoodColor = "#54D68B";
    private const string WarnColor = "#FFC857";
    private const string BadColor = "#FF6B6B";
    private const string InfoColor = "#4CC2FF";

    private readonly IDroneRepository droneRepository;
    private readonly IMissionRepository missionRepository;
    private readonly IMissionSerializer missionSerializer;
    private readonly FlightService flightService;
    private readonly CommandService commandService;
    private readonly ICommandSigner signer;
    private readonly EnvironmentSimulator environmentSimulator;
    private readonly IIncidentJournal incidentJournal;
    private readonly SafetyPolicy policy;
    private readonly User currentUser;
    private readonly DispatcherTimer timer;

    private DroneItemViewModel? selectedDrone;
    private MissionItemViewModel? selectedMission;
    private string targetX = "180";
    private string targetY = "120";
    private string targetAltitude = "50";
    private string statusMessage = "Система готова. Проверьте задание и выполните полёт.";
    private string statusColor = GoodColor;
    private int renderedIncidentCount;
    private bool disposed;

    public MainViewModel(
        IDroneRepository droneRepository,
        IMissionRepository missionRepository,
        IMissionSerializer missionSerializer,
        FlightService flightService,
        CommandService commandService,
        ICommandSigner signer,
        EnvironmentSimulator environmentSimulator,
        IIncidentJournal incidentJournal,
        SafetyPolicy policy,
        User currentUser)
    {
        this.droneRepository = droneRepository ?? throw new ArgumentNullException(nameof(droneRepository));
        this.missionRepository = missionRepository ?? throw new ArgumentNullException(nameof(missionRepository));
        this.missionSerializer = missionSerializer ?? throw new ArgumentNullException(nameof(missionSerializer));
        this.flightService = flightService ?? throw new ArgumentNullException(nameof(flightService));
        this.commandService = commandService ?? throw new ArgumentNullException(nameof(commandService));
        this.signer = signer ?? throw new ArgumentNullException(nameof(signer));
        this.environmentSimulator = environmentSimulator ?? throw new ArgumentNullException(nameof(environmentSimulator));
        this.incidentJournal = incidentJournal ?? throw new ArgumentNullException(nameof(incidentJournal));
        this.policy = policy ?? throw new ArgumentNullException(nameof(policy));
        this.currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));

        Drones = new ObservableCollection<DroneItemViewModel>(
            droneRepository.GetAll().Select(drone => new DroneItemViewModel(drone)));

        Missions = new ObservableCollection<MissionItemViewModel>(
            missionRepository.GetAll().Select(mission => new MissionItemViewModel(mission)));

        Incidents = new ObservableCollection<Incident>();

        TakeoffCommand = new RelayCommand(
            _ => SendCommand(CommandType.Takeoff),
            _ => SelectedDrone?.Drone.State == DroneState.OnBase);

        LandCommand = new RelayCommand(
            _ => SendCommand(CommandType.Land),
            _ => SelectedDrone?.Drone.State is DroneState.Flying or DroneState.Returning);

        ReturnCommand = new RelayCommand(
            _ => SendCommand(CommandType.ReturnToBase),
            _ => SelectedDrone?.Drone.State == DroneState.Flying);

        FlyToCommand = new RelayCommand(
            _ => FlyTo(),
            _ => SelectedDrone?.Drone.State == DroneState.Flying);

        ExecuteMissionCommand = new RelayCommand(
            _ => ExecuteMission(),
            _ => SelectedDrone?.Drone.State == DroneState.OnBase && SelectedMission is not null);

        NewMissionCommand = new RelayCommand(
            _ => NewMissionRequested?.Invoke(this, EventArgs.Empty),
            _ => CanEditMissions);

        EditMissionCommand = new RelayCommand(
            _ => EditMissionRequested?.Invoke(this, EventArgs.Empty),
            _ => CanEditMissions && SelectedMission is not null);

        DeleteMissionCommand = new RelayCommand(
            _ => DeleteMissionRequested?.Invoke(this, EventArgs.Empty),
            _ => CanEditMissions && SelectedMission is not null);

        SimulateCommand = new RelayCommand(
            _ => Simulate(),
            _ => SelectedDrone is not null);

        RestoreConnectionCommand = new RelayCommand(
            _ => RestoreConnection(),
            _ => SelectedDrone is not null
                 && SelectedDrone.Drone.Channel != ChannelState.Normal);

        SelectedDrone = Drones.FirstOrDefault();
        SelectedMission = Missions.FirstOrDefault();

        timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };

        timer.Tick += (_, _) => Refresh();
        timer.Start();

        Refresh();
    }

    public ObservableCollection<DroneItemViewModel> Drones { get; }

    public ObservableCollection<MissionItemViewModel> Missions { get; }

    public ObservableCollection<Incident> Incidents { get; }

    public IReadOnlyList<GeoZone> ForbiddenZones => policy.ForbiddenZones;

    public SafetyPolicy Policy => policy;

    public RelayCommand TakeoffCommand { get; }

    public RelayCommand LandCommand { get; }

    public RelayCommand ReturnCommand { get; }

    public RelayCommand FlyToCommand { get; }

    public RelayCommand ExecuteMissionCommand { get; }

    public RelayCommand NewMissionCommand { get; }

    public RelayCommand EditMissionCommand { get; }

    public RelayCommand DeleteMissionCommand { get; }

    public RelayCommand SimulateCommand { get; }

    public RelayCommand RestoreConnectionCommand { get; }

    public event EventHandler? MapInvalidated;

    public event EventHandler? NewMissionRequested;

    public event EventHandler? EditMissionRequested;

    public event EventHandler? DeleteMissionRequested;

    public DroneItemViewModel? SelectedDrone
    {
        get => selectedDrone;
        set
        {
            if (!SetProperty(ref selectedDrone, value))
                return;

            OnPropertyChanged(nameof(HasSelectedDrone));
            RefreshCommands();
            MapInvalidated?.Invoke(this, EventArgs.Empty);
        }
    }

    public MissionItemViewModel? SelectedMission
    {
        get => selectedMission;
        set
        {
            if (!SetProperty(ref selectedMission, value))
                return;

            RefreshCommands();
            MapInvalidated?.Invoke(this, EventArgs.Empty);
        }
    }

    public string TargetX
    {
        get => targetX;
        set => SetProperty(ref targetX, value);
    }

    public string TargetY
    {
        get => targetY;
        set => SetProperty(ref targetY, value);
    }

    public string TargetAltitude
    {
        get => targetAltitude;
        set => SetProperty(ref targetAltitude, value);
    }

    public string StatusMessage
    {
        get => statusMessage;
        private set => SetProperty(ref statusMessage, value);
    }

    public string StatusColor
    {
        get => statusColor;
        private set => SetProperty(ref statusColor, value);
    }

    public string CurrentTimeText => DateTime.Now.ToString("dd.MM.yyyy · HH:mm:ss");

    public string UserCaption => $"{currentUser.Name} · {(currentUser.Role == UserRole.Admin ? "администратор" : "оператор")}";

    public bool HasSelectedDrone => SelectedDrone is not null;

    public bool CanEditMissions => currentUser.CanControlFlight;

    public int FleetCount => Drones.Count;

    public int DronesOnBase => Drones.Count(item => item.Drone.State == DroneState.OnBase);

    public int DronesInAir => Drones.Count(
        item => item.Drone.State is DroneState.Flying or DroneState.Returning);

    public int DronesCharging => Drones.Count(item => item.Drone.State == DroneState.Charging);

    public int AverageBattery => Drones.Count == 0
        ? 0
        : (int)Math.Round(Drones.Average(item => item.Drone.Battery));

    public int IncidentCount => Incidents.Count;

    public int IncidentsToday => incidentJournal.All.Count(
        incident => incident.OccurredAt >= DateTimeOffset.Now.AddDays(-1));

    public bool HasIncidents => Incidents.Count > 0;

    public void Refresh()
    {
        if (disposed)
            return;

        foreach (DroneItemViewModel drone in Drones)
            drone.Refresh();

        RefreshIncidents();

        OnPropertyChanged(nameof(CurrentTimeText));
        OnPropertyChanged(nameof(FleetCount));
        OnPropertyChanged(nameof(DronesOnBase));
        OnPropertyChanged(nameof(DronesInAir));
        OnPropertyChanged(nameof(DronesCharging));
        OnPropertyChanged(nameof(AverageBattery));
        OnPropertyChanged(nameof(IncidentsToday));
        OnPropertyChanged(nameof(IncidentCount));
        OnPropertyChanged(nameof(HasIncidents));

        RefreshCommands();
        MapInvalidated?.Invoke(this, EventArgs.Empty);
    }

    public MissionEditorViewModel CreateMissionEditorViewModel(Mission? mission)
    {
        return new MissionEditorViewModel(missionRepository, missionSerializer, policy, mission);
    }

    public void ReloadMissions(string? selectName)
    {
        Missions.Clear();

        foreach (Mission mission in missionRepository.GetAll())
            Missions.Add(new MissionItemViewModel(mission));

        MissionItemViewModel? target = null;

        if (!string.IsNullOrWhiteSpace(selectName))
        {
            target = Missions.FirstOrDefault(
                item => string.Equals(item.Name, selectName, StringComparison.Ordinal));
        }

        SelectedMission = target ?? Missions.FirstOrDefault();
        Refresh();
    }

    public void ReportMissionSaved(string name)
    {
        SetStatus($"Задание «{name}» сохранено.", GoodColor);
    }

    public bool DeleteSelectedMission()
    {
        MissionItemViewModel? selected = SelectedMission;

        if (selected is null || !CanEditMissions)
            return false;

        string? nextName = null;
        int index = Missions.IndexOf(selected);

        if (Missions.Count > 1)
        {
            int nextIndex = index >= Missions.Count - 1 ? index - 1 : index + 1;

            if (nextIndex >= 0 && nextIndex < Missions.Count)
                nextName = Missions[nextIndex].Name;
        }

        try
        {
            missionRepository.Remove(selected.Name);
        }
        catch (InvalidOperationException ex)
        {
            SetStatus($"Не удалось удалить задание: {ex.Message}", BadColor);
            return false;
        }

        ReloadMissions(nextName);
        SetStatus($"Задание «{selected.Name}» удалено.", InfoColor);
        return true;
    }

    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        timer.Stop();
    }

    private void SendCommand(CommandType type)
    {
        DroneItemViewModel? item = SelectedDrone;

        if (item is null)
            return;

        DroneCommand command = CreateCommand(item.Drone, type, 0, 0, 0);
        ValidationResult result = commandService.Execute(currentUser, item.Drone, command);

        if (!result.IsValid)
        {
            RecordRejected(item.Drone, result.Error);
            SetStatus($"Команда отклонена: {result.Error}", BadColor);
            Refresh();
            return;
        }

        SetStatus(
            $"{GetCommandName(type)}: {item.Name}. Заряд {item.Drone.Battery}%.",
            GoodColor);

        CheckLowBattery(item.Drone);
        Refresh();
    }

    private void FlyTo()
    {
        DroneItemViewModel? item = SelectedDrone;

        if (item is null)
            return;

        if (!TryParse(TargetX, out double x)
            || !TryParse(TargetY, out double y)
            || !TryParse(TargetAltitude, out double altitude))
        {
            SetStatus("Проверьте координаты: X, Y и высота должны быть числами.", WarnColor);
            return;
        }

        if (altitude < 0)
        {
            SetStatus("Высота не может быть отрицательной.", WarnColor);
            return;
        }

        DroneCommand command = CreateCommand(item.Drone, CommandType.FlyTo, x, y, altitude);
        ValidationResult result = commandService.Execute(currentUser, item.Drone, command);

        if (!result.IsValid)
        {
            RecordRejected(item.Drone, result.Error);
            SetStatus($"Команда отклонена: {result.Error}", BadColor);
            Refresh();
            return;
        }

        SetStatus(
            $"Полёт в точку ({x:F0}; {y:F0}; {altitude:F0}). Заряд {item.Drone.Battery}%.",
            GoodColor);

        CheckLowBattery(item.Drone);
        Refresh();
    }

    private void ExecuteMission()
    {
        DroneItemViewModel? drone = SelectedDrone;
        MissionItemViewModel? mission = SelectedMission;

        if (drone is null || mission is null)
            return;

        try
        {
            flightService.Fly(currentUser, drone.Drone, mission.Mission);
            SetStatus(
                $"Миссия «{mission.Name}» выполнена. Заряд {drone.Drone.Battery}%.",
                GoodColor);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            RecordRejected(drone.Drone, $"Миссия «{mission.Name}»: {ex.Message}");
            SetStatus($"Миссия не выполнена: {ex.Message}", BadColor);
        }

        Refresh();
    }

    private void Simulate()
    {
        DroneItemViewModel? item = SelectedDrone;

        if (item is null)
            return;

        SimulationResult result = environmentSimulator.Simulate(item.Drone);
        SetStatus(result.Message, result.Incident is null ? InfoColor : WarnColor);

        SimulationResult? lowBattery = environmentSimulator.CheckLowBattery(item.Drone);

        if (lowBattery is not null)
            SetStatus(lowBattery.Message, BadColor);

        Refresh();
    }

    private void RestoreConnection()
    {
        DroneItemViewModel? item = SelectedDrone;

        if (item is null)
            return;

        SimulationResult result = environmentSimulator.RestoreConnection(item.Drone);
        SetStatus(result.Message, GoodColor);
        Refresh();
    }

    private void CheckLowBattery(Drone drone)
    {
        SimulationResult? result = environmentSimulator.CheckLowBattery(drone);

        if (result is not null)
            SetStatus(result.Message, BadColor);
    }

    private DroneCommand CreateCommand(
        Drone drone,
        CommandType type,
        double x,
        double y,
        double altitude)
    {
        var unsigned = new DroneCommand(
            type,
            drone.Name,
            x,
            y,
            altitude,
            DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            Guid.NewGuid().ToString("N"),
            "");

        return unsigned.WithSignature(signer.Sign(unsigned));
    }

    private void RecordRejected(Drone drone, string error)
    {
        incidentJournal.Record(
            new Incident(
                DateTimeOffset.UtcNow,
                drone.Name,
                IncidentType.CommandRejected,
                error));
    }

    private void RefreshIncidents()
    {
        if (renderedIncidentCount == incidentJournal.All.Count)
            return;

        renderedIncidentCount = incidentJournal.All.Count;
        Incidents.Clear();

        foreach (Incident incident in incidentJournal.All.OrderByDescending(item => item.OccurredAt))
            Incidents.Add(incident);
    }

    private void RefreshCommands()
    {
        TakeoffCommand.RaiseCanExecuteChanged();
        LandCommand.RaiseCanExecuteChanged();
        ReturnCommand.RaiseCanExecuteChanged();
        FlyToCommand.RaiseCanExecuteChanged();
        ExecuteMissionCommand.RaiseCanExecuteChanged();
        NewMissionCommand.RaiseCanExecuteChanged();
        EditMissionCommand.RaiseCanExecuteChanged();
        DeleteMissionCommand.RaiseCanExecuteChanged();
        SimulateCommand.RaiseCanExecuteChanged();
        RestoreConnectionCommand.RaiseCanExecuteChanged();
    }

    private void SetStatus(string message, string color)
    {
        StatusMessage = message;
        StatusColor = color;
    }

    private static bool TryParse(string? text, out double value)
    {
        string normalized = (text ?? "").Replace(',', '.');

        return double.TryParse(
            normalized,
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out value);
    }

    private static string GetCommandName(CommandType type)
    {
        return type switch
        {
            CommandType.Takeoff => "Взлёт выполнен",
            CommandType.Land => "Посадка выполнена",
            CommandType.ReturnToBase => "Возврат на базу выполнен",
            CommandType.FlyTo => "Команда выполнена",
            _ => type.ToString()
        };
    }
}
