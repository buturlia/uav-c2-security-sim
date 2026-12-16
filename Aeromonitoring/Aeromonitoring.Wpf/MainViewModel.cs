using System.Collections.ObjectModel;
using System.Diagnostics;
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
    private readonly FleetSimulation fleetSimulation;
    private readonly SafetyPolicy policy;
    private readonly User operatorUser;
    private readonly User adminUser;
    private User currentUser;
    private readonly DispatcherTimer timer;
    private readonly Stopwatch stepWatch = new();

    private DroneItemViewModel? selectedDrone;
    private MissionItemViewModel? selectedMission;
    private string targetX = "2500";
    private string targetY = "1500";
    private string targetAltitude = "50";
    private string customSpeed = "720";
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
        FleetSimulation fleetSimulation,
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
        this.fleetSimulation = fleetSimulation ?? throw new ArgumentNullException(nameof(fleetSimulation));
        this.policy = policy ?? throw new ArgumentNullException(nameof(policy));
        this.currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));

        operatorUser = currentUser.Role == UserRole.Operator
            ? currentUser
            : new User("Оператор", UserRole.Operator);

        adminUser = currentUser.Role == UserRole.Admin
            ? currentUser
            : new User("Администратор", UserRole.Admin);

        Drones = new ObservableCollection<DroneItemViewModel>(
            droneRepository.GetAll().Select(drone => new DroneItemViewModel(drone, flightService)));

        Missions = new ObservableCollection<MissionItemViewModel>(
            missionRepository.GetAll().Select(mission => new MissionItemViewModel(mission)));

        Incidents = new ObservableCollection<Incident>();

        TakeoffCommand = new RelayCommand(
            _ => SendCommand(CommandType.Takeoff),
            _ => CanControlFlight
                 && (SelectedDrone?.Drone.State is DroneState.OnBase or DroneState.Charging));

        LandCommand = new RelayCommand(
            _ => SendCommand(CommandType.Land),
            _ => CanControlFlight
                 && (SelectedDrone?.Drone.State is DroneState.Flying or DroneState.Returning));

        ReturnCommand = new RelayCommand(
            _ => SendCommand(CommandType.ReturnToBase),
            _ => CanControlFlight && SelectedDrone?.Drone.State == DroneState.Flying);

        FlyToCommand = new RelayCommand(
            _ => FlyTo(),
            _ => CanControlFlight && SelectedDrone?.Drone.State == DroneState.Flying);

        ExecuteMissionCommand = new RelayCommand(
            _ => ExecuteMission(),
            _ => CanControlFlight
                 && SelectedMission is not null
                 && (SelectedDrone?.Drone.State is DroneState.OnBase or DroneState.Charging));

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

        SwitchUserCommand = new RelayCommand(_ => SwitchUser());

        ExportIncidentsCommand = new RelayCommand(
            _ => ExportIncidents(),
            _ => CanExportJournal && incidentJournal.All.Count > 0);

        TogglePauseCommand = new RelayCommand(_ => TogglePause());

        SetSpeedCommand = new RelayCommand(parameter => SetSimulationSpeed(parameter));

        ApplySpeedCommand = new RelayCommand(_ => SetSimulationSpeed(CustomSpeed));

        SelectedDrone = Drones.FirstOrDefault();
        SelectedMission = Missions.FirstOrDefault();

        timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(100)
        };

        timer.Tick += (_, _) => OnSimulationTick();
        stepWatch.Start();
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

    public RelayCommand SwitchUserCommand { get; }

    public RelayCommand ExportIncidentsCommand { get; }

    public RelayCommand TogglePauseCommand { get; }

    public RelayCommand SetSpeedCommand { get; }

    public RelayCommand ApplySpeedCommand { get; }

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

    public string CustomSpeed
    {
        get => customSpeed;
        set => SetProperty(ref customSpeed, value);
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

    public string CurrentTimeText =>
        fleetSimulation.Clock.GetLocalNow().ToString("dd.MM.yyyy · HH:mm:ss");

    public string UserCaption => $"{currentUser.Name} · {(currentUser.Role == UserRole.Admin ? "администратор" : "оператор")}";

    public string PauseButtonText => fleetSimulation.Clock.IsPaused ? "Продолжить" : "Пауза";

    public string SimulationSpeedText
    {
        get
        {
            string label = FormatSpeed(fleetSimulation.Clock.TimeMultiplier);
            return fleetSimulation.Clock.IsPaused ? $"{label} · ПАУЗА" : label;
        }
    }

    public bool HasSelectedDrone => SelectedDrone is not null;

    public bool CanEditMissions => currentUser.CanControlFlight;

    public bool CanControlFlight => currentUser.CanControlFlight;

    public bool CanExportJournal => currentUser.Role == UserRole.Admin;

    public string ExportButtonToolTip => CanExportJournal
        ? "Сохранить журнал инцидентов в файл (CSV или TXT)"
        : "Экспорт журнала доступен администратору. Нажмите «Сменить роль».";

    public int FleetCount => Drones.Count;

    public int DronesOnBase => Drones.Count(
        item => item.Drone.State is DroneState.OnBase or DroneState.Charging);

    public int DronesInAir => Drones.Count(
        item => item.Drone.State is DroneState.Flying or DroneState.Returning);

    public int DronesCharging => Drones.Count(item => item.Drone.State == DroneState.Charging);

    public int AverageBattery => Drones.Count == 0
        ? 0
        : (int)Math.Round(Drones.Average(item => item.Drone.Battery));

    public int IncidentCount => Incidents.Count;

    public int IncidentsToday => incidentJournal.All.Count(
        incident => incident.OccurredAt >= fleetSimulation.Clock.GetUtcNow().AddDays(-1));

    public bool HasIncidents => Incidents.Count > 0;

    public void Refresh()
    {
        if (disposed)
            return;

        foreach (DroneItemViewModel drone in Drones)
            drone.Refresh();

        RefreshIncidents();

        OnPropertyChanged(nameof(CurrentTimeText));
        OnPropertyChanged(nameof(PauseButtonText));
        OnPropertyChanged(nameof(SimulationSpeedText));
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

    private void OnSimulationTick()
    {
        if (disposed)
            return;

        TimeSpan elapsed = stepWatch.Elapsed;
        stepWatch.Restart();

        if (elapsed > TimeSpan.FromMilliseconds(500))
            elapsed = TimeSpan.FromMilliseconds(500);

        SimulationTickResult result = fleetSimulation.Step(elapsed);

        if (result.SimulatedElapsed <= TimeSpan.Zero)
            return;

        if (result.Messages.Count > 0)
            SetStatus(result.Messages[^1], result.HasAlerts ? WarnColor : InfoColor);

        Refresh();
    }

    private void SwitchUser()
    {
        currentUser = currentUser.Role == UserRole.Admin ? operatorUser : adminUser;

        OnPropertyChanged(nameof(UserCaption));
        OnPropertyChanged(nameof(CanControlFlight));
        OnPropertyChanged(nameof(CanEditMissions));
        OnPropertyChanged(nameof(CanExportJournal));
        OnPropertyChanged(nameof(ExportButtonToolTip));

        SetStatus(
            currentUser.Role == UserRole.Admin
                ? "Вход выполнен: администратор. Управление полётом недоступно."
                : "Вход выполнен: оператор. Управление полётом доступно.",
            InfoColor);

        RefreshCommands();
    }

    private void ExportIncidents()
    {
        if (!CanExportJournal)
        {
            SetStatus("Экспорт журнала доступен только администратору.", WarnColor);
            return;
        }

        List<Incident> incidents = incidentJournal.All
            .OrderBy(incident => incident.OccurredAt)
            .ToList();

        if (incidents.Count == 0)
        {
            SetStatus("Журнал пуст — экспортировать нечего.", WarnColor);
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Экспорт журнала инцидентов",
            Filter = "CSV (*.csv)|*.csv|Текстовый файл (*.txt)|*.txt",
            DefaultExt = ".csv",
            AddExtension = true,
            FileName = $"incidents_{DateTime.Now:yyyyMMdd_HHmmss}"
        };

        if (dialog.ShowDialog() != true)
            return;

        bool asText = string.Equals(
            System.IO.Path.GetExtension(dialog.FileName),
            ".txt",
            StringComparison.OrdinalIgnoreCase);

        try
        {
            string content = asText ? BuildIncidentsText(incidents) : BuildIncidentsCsv(incidents);

            System.IO.File.WriteAllText(
                dialog.FileName,
                content,
                new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            SetStatus(
                $"Журнал экспортирован: {incidents.Count} записей → {dialog.FileName}",
                GoodColor);
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            SetStatus($"Не удалось сохранить журнал: {ex.Message}", BadColor);
        }
    }

    private static string BuildIncidentsCsv(IEnumerable<Incident> incidents)
    {
        var builder = new System.Text.StringBuilder();
        builder.AppendLine("Время;Аппарат;Тип;Описание;X;Y");

        foreach (Incident incident in incidents)
        {
            string time = incident.OccurredAt.ToLocalTime()
                .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            string x = incident.X?.ToString("F0", CultureInfo.InvariantCulture) ?? "";
            string y = incident.Y?.ToString("F0", CultureInfo.InvariantCulture) ?? "";

            builder.AppendLine(string.Join(
                ";",
                EscapeCsv(time),
                EscapeCsv(incident.DroneName),
                EscapeCsv(incident.TypeName),
                EscapeCsv(incident.Description),
                x,
                y));
        }

        return builder.ToString();
    }

    private static string BuildIncidentsText(IEnumerable<Incident> incidents)
    {
        var builder = new System.Text.StringBuilder();

        foreach (Incident incident in incidents)
        {
            string date = incident.OccurredAt.ToLocalTime()
                .ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

            builder.AppendLine($"{date} {incident}");
        }

        return builder.ToString();
    }

    private static string EscapeCsv(string value)
    {
        if (value.IndexOfAny(new[] { ';', '"', '\n', '\r' }) < 0)
            return value;

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private void TogglePause()
    {
        fleetSimulation.TogglePause();
        OnPropertyChanged(nameof(PauseButtonText));
        OnPropertyChanged(nameof(SimulationSpeedText));

        SetStatus(
            fleetSimulation.Clock.IsPaused ? "Симуляция приостановлена." : "Симуляция продолжена.",
            InfoColor);
    }

    private void SetSimulationSpeed(object? parameter)
    {
        string text = Convert.ToString(parameter, CultureInfo.InvariantCulture) ?? "";
        text = text.Replace(',', '.');

        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double multiplier))
        {
            SetStatus("Некорректный множитель времени.", WarnColor);
            return;
        }

        try
        {
            fleetSimulation.SetTimeMultiplier(multiplier);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            SetStatus(ex.Message, WarnColor);
            return;
        }

        CustomSpeed = multiplier.ToString("0.###", CultureInfo.InvariantCulture);

        OnPropertyChanged(nameof(SimulationSpeedText));
        SetStatus($"Скорость симуляции: {FormatSpeed(multiplier)}.", InfoColor);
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

        if (type is CommandType.Land or CommandType.ReturnToBase)
            flightService.CancelMission(item.Drone);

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

        flightService.CancelMission(item.Drone);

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
            flightService.StartMission(currentUser, drone.Drone, mission.Mission);
            SetStatus(
                $"Миссия «{mission.Name}» запущена: {drone.Name}. Заряд {drone.Drone.Battery}%.",
                GoodColor);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            RecordRejected(drone.Drone, $"Миссия «{mission.Name}»: {ex.Message}");
            SetStatus($"Миссия не запущена: {ex.Message}", BadColor);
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
                fleetSimulation.Clock.GetUtcNow(),
                drone.Name,
                IncidentType.CommandRejected,
                error,
                drone.Position.X,
                drone.Position.Y));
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
        ExportIncidentsCommand.RaiseCanExecuteChanged();
    }

    private void SetStatus(string message, string color)
    {
        StatusMessage = message;
        StatusColor = color;
    }

    private static string FormatSpeed(double multiplier)
    {
        return multiplier switch
        {
            1 => "1× · реальное время",
            60 => "60× · 1 мин / 1 с",
            720 => "720× · 1 ч / 5 с",
            3600 => "3600× · 1 ч / 1 с",
            _ => $"{multiplier:0.#}×"
        };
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