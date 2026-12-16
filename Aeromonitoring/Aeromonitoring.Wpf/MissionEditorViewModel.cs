using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using Aeromonitoring.Application;
using Aeromonitoring.Domain;

namespace Aeromonitoring.Wpf;

public class MissionEditorViewModel : ObservableObject
{
    private const string GoodColor = "#54D68B";
    private const string WarnColor = "#FFC857";
    private const string BadColor = "#FF6B6B";
    private const string InfoColor = "#4CC2FF";
    private const string MutedColor = "#8FA6C0";

    private static readonly CultureInfo RussianCulture = CultureInfo.GetCultureInfo("ru-RU");

    private static readonly string[] DepartureFormats =
    {
        "dd.MM.yyyy HH:mm",
        "dd.MM.yyyy HH:mm:ss",
        "d.M.yyyy H:mm",
        "d.M.yyyy H:mm:ss"
    };

    private readonly IMissionRepository repository;
    private readonly IMissionSerializer serializer;
    private readonly SafetyPolicy policy;
    private readonly string? originalName;

    private string name;
    private string departureTimeText;
    private PriorityOption selectedPriority;
    private RoutePointEditorViewModel? selectedPoint;
    private string statusMessage;
    private string statusColor;
    private string summaryText;
    private string policyText;
    private string policyColor;

    public MissionEditorViewModel(
        IMissionRepository repository,
        IMissionSerializer serializer,
        SafetyPolicy policy,
        Mission? mission)
    {
        this.repository = repository ?? throw new ArgumentNullException(nameof(repository));
        this.serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        this.policy = policy ?? throw new ArgumentNullException(nameof(policy));

        PriorityOptions = new[]
        {
            new PriorityOption(MissionPriority.Low, "Низкий"),
            new PriorityOption(MissionPriority.Normal, "Обычный"),
            new PriorityOption(MissionPriority.High, "Высокий")
        };

        Points = new ObservableCollection<RoutePointEditorViewModel>();

        AddPointCommand = new RelayCommand(_ => AddPoint());
        RemovePointCommand = new RelayCommand(_ => RemoveSelectedPoint(), _ => SelectedPoint is not null);
        MovePointUpCommand = new RelayCommand(_ => MoveSelectedPoint(-1), _ => CanMoveSelectedPoint(-1));
        MovePointDownCommand = new RelayCommand(_ => MoveSelectedPoint(1), _ => CanMoveSelectedPoint(1));

        summaryText = "";
        policyText = "";
        policyColor = InfoColor;

        if (mission is null)
        {
            originalName = null;
            name = "";
            departureTimeText = FormatDeparture(DateTimeOffset.Now.AddMinutes(15));
            selectedPriority = PriorityOptions.First(option => option.Value == MissionPriority.Normal);
            statusMessage = "Заполните поля, добавьте точки маршрута и сохраните задание или импортируйте его из файла.";
            statusColor = InfoColor;
        }
        else
        {
            originalName = mission.Name;
            name = mission.Name;
            departureTimeText = FormatDeparture(mission.DepartureTime);
            selectedPriority = PriorityOptions.FirstOrDefault(option => option.Value == mission.Priority)
                ?? PriorityOptions[1];

            foreach (RoutePoint point in mission.Points)
            {
                AddPointRow(new RoutePointEditorViewModel
                {
                    X = FormatNumber(point.X),
                    Y = FormatNumber(point.Y),
                    Altitude = FormatNumber(point.Altitude)
                });
            }

            statusMessage = "Измените параметры задания и нажмите «Сохранить».";
            statusColor = InfoColor;
        }

        SelectedPoint = Points.FirstOrDefault();
        UpdateSummary();
    }

    public string WindowTitle => originalName is null
        ? "Новое полётное задание"
        : $"Редактирование задания «{originalName}»";

    public string ModeCaption => originalName is null ? "НОВОЕ ЗАДАНИЕ" : "РЕДАКТИРОВАНИЕ";

    public IReadOnlyList<PriorityOption> PriorityOptions { get; }

    public ObservableCollection<RoutePointEditorViewModel> Points { get; }

    public RelayCommand AddPointCommand { get; }

    public RelayCommand RemovePointCommand { get; }

    public RelayCommand MovePointUpCommand { get; }

    public RelayCommand MovePointDownCommand { get; }

    public string? SavedMissionName { get; private set; }

    public string Name
    {
        get => name;
        set => SetProperty(ref name, value);
    }

    public string DepartureTimeText
    {
        get => departureTimeText;
        set => SetProperty(ref departureTimeText, value);
    }

    public PriorityOption SelectedPriority
    {
        get => selectedPriority;
        set => SetProperty(ref selectedPriority, value ?? PriorityOptions[1]);
    }

    public RoutePointEditorViewModel? SelectedPoint
    {
        get => selectedPoint;
        set
        {
            if (!SetProperty(ref selectedPoint, value))
                return;

            RefreshPointCommands();
        }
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

    public string SummaryText
    {
        get => summaryText;
        private set => SetProperty(ref summaryText, value);
    }

    public string PolicyText
    {
        get => policyText;
        private set => SetProperty(ref policyText, value);
    }

    public string PolicyColor
    {
        get => policyColor;
        private set => SetProperty(ref policyColor, value);
    }

    public bool HasNoPoints => Points.Count == 0;

    public bool TrySave()
    {
        if (!TryBuildMission(out Mission? mission, out string error))
        {
            SetStatus(error, BadColor);
            return false;
        }

        try
        {
            if (originalName is null)
            {
                if (repository.FindByName(mission!.Name) is not null)
                {
                    SetStatus(
                        $"Задание с названием «{mission.Name}» уже существует. Укажите другое название.",
                        BadColor);
                    return false;
                }

                repository.Add(mission);
            }
            else
            {
                Mission? sameName = repository.FindByName(mission!.Name);

                if (sameName is not null
                    && !string.Equals(mission.Name, originalName, StringComparison.Ordinal))
                {
                    SetStatus(
                        $"Задание с названием «{mission.Name}» уже существует. Укажите другое название.",
                        BadColor);
                    return false;
                }

                repository.Replace(originalName, mission);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            SetStatus($"Не удалось сохранить задание: {ex.Message}", BadColor);
            return false;
        }

        SavedMissionName = mission!.Name;
        return true;
    }

    public bool TryPrepareExport(out string json, out string suggestedFileName)
    {
        json = "";
        suggestedFileName = "mission.json";

        if (!TryBuildMission(out Mission? mission, out string error))
        {
            SetStatus(error, BadColor);
            return false;
        }

        json = serializer.Serialize(mission!);
        suggestedFileName = BuildFileName(mission!.Name);
        return true;
    }

    public bool LoadFromJson(string json)
    {
        Mission mission;

        try
        {
            mission = serializer.Deserialize(json);
        }
        catch (MissionFormatException ex)
        {
            SetStatus($"Не удалось импортировать задание: {ex.Message}", BadColor);
            return false;
        }

        Name = mission.Name;
        DepartureTimeText = FormatDeparture(mission.DepartureTime);
        SelectedPriority = PriorityOptions.FirstOrDefault(option => option.Value == mission.Priority)
            ?? PriorityOptions[1];

        ClearPointRows();

        foreach (RoutePoint point in mission.Points)
        {
            AddPointRow(new RoutePointEditorViewModel
            {
                X = FormatNumber(point.X),
                Y = FormatNumber(point.Y),
                Altitude = FormatNumber(point.Altitude)
            });
        }

        OnPropertyChanged(nameof(HasNoPoints));
        SelectedPoint = Points.FirstOrDefault();
        RefreshPointCommands();
        UpdateSummary();
        SetStatus("Задание загружено из файла. Проверьте поля и нажмите «Сохранить».", InfoColor);
        return true;
    }

    public void ReportExported(string path)
    {
        SetStatus($"Задание экспортировано: {path}", GoodColor);
    }

    public void ReportError(string message)
    {
        SetStatus(message, BadColor);
    }

    private void AddPoint()
    {
        double nextX = 50;
        double nextY = 50;
        double nextAltitude = 50;
        RoutePointEditorViewModel? last = Points.LastOrDefault();

        if (last is not null
            && TryParseNumber(last.X, out double lastX)
            && TryParseNumber(last.Y, out double lastY)
            && TryParseNumber(last.Altitude, out double lastAltitude)
            && double.IsFinite(lastX)
            && double.IsFinite(lastY)
            && double.IsFinite(lastAltitude))
        {
            nextX = lastX + 50;
            nextY = lastY;
            nextAltitude = lastAltitude;
        }

        var point = new RoutePointEditorViewModel
        {
            X = FormatNumber(nextX),
            Y = FormatNumber(nextY),
            Altitude = FormatNumber(nextAltitude)
        };

        AddPointRow(point);
        OnPropertyChanged(nameof(HasNoPoints));
        SelectedPoint = point;
        RefreshPointCommands();
        UpdateSummary();
    }

    private void RemoveSelectedPoint()
    {
        RoutePointEditorViewModel? point = SelectedPoint;

        if (point is null)
            return;

        int index = Points.IndexOf(point);
        point.PropertyChanged -= OnPointPropertyChanged;
        Points.Remove(point);
        RefreshNumbers();
        OnPropertyChanged(nameof(HasNoPoints));
        SelectedPoint = Points.Count == 0 ? null : Points[Math.Min(index, Points.Count - 1)];
        RefreshPointCommands();
        UpdateSummary();
    }

    private void MoveSelectedPoint(int delta)
    {
        RoutePointEditorViewModel? point = SelectedPoint;

        if (point is null)
            return;

        int index = Points.IndexOf(point);
        int newIndex = index + delta;

        if (newIndex < 0 || newIndex >= Points.Count)
            return;

        Points.Move(index, newIndex);
        RefreshNumbers();
        SelectedPoint = point;
        RefreshPointCommands();
        UpdateSummary();
    }

    private bool CanMoveSelectedPoint(int delta)
    {
        if (SelectedPoint is null)
            return false;

        int index = Points.IndexOf(SelectedPoint);
        int newIndex = index + delta;
        return index >= 0 && newIndex >= 0 && newIndex < Points.Count;
    }

    private void AddPointRow(RoutePointEditorViewModel point)
    {
        point.PropertyChanged += OnPointPropertyChanged;
        Points.Add(point);
        RefreshNumbers();
    }

    private void ClearPointRows()
    {
        foreach (RoutePointEditorViewModel point in Points)
            point.PropertyChanged -= OnPointPropertyChanged;

        Points.Clear();
    }

    private void RefreshNumbers()
    {
        for (int i = 0; i < Points.Count; i++)
            Points[i].Number = i + 1;
    }

    private void RefreshPointCommands()
    {
        RemovePointCommand.RaiseCanExecuteChanged();
        MovePointUpCommand.RaiseCanExecuteChanged();
        MovePointDownCommand.RaiseCanExecuteChanged();
    }

    private void OnPointPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(RoutePointEditorViewModel.X)
            or nameof(RoutePointEditorViewModel.Y)
            or nameof(RoutePointEditorViewModel.Altitude))
        {
            UpdateSummary();
        }
    }

    private bool TryBuildMission(out Mission? mission, out string error)
    {
        mission = null;

        string trimmedName = (Name ?? "").Trim();

        if (trimmedName.Length == 0)
        {
            error = "Укажите название задания.";
            return false;
        }

        if (!TryParseDeparture(DepartureTimeText, out DateTimeOffset departureTime))
        {
            error = "Время вылета должно быть в формате дд.мм.гггг чч:мм, например 20.12.2026 09:30.";
            return false;
        }

        if (Points.Count == 0)
        {
            error = "Добавьте хотя бы одну точку маршрута.";
            return false;
        }

        var result = new Mission(trimmedName, departureTime, SelectedPriority?.Value ?? MissionPriority.Normal);

        for (int i = 0; i < Points.Count; i++)
        {
            RoutePointEditorViewModel point = Points[i];
            int number = i + 1;

            if (!TryParseNumber(point.X, out double x) || !double.IsFinite(x))
            {
                error = $"Точка {number}: координата X должна быть числом.";
                return false;
            }

            if (!TryParseNumber(point.Y, out double y) || !double.IsFinite(y))
            {
                error = $"Точка {number}: координата Y должна быть числом.";
                return false;
            }

            if (!TryParseNumber(point.Altitude, out double altitude) || !double.IsFinite(altitude))
            {
                error = $"Точка {number}: высота должна быть числом.";
                return false;
            }

            if (altitude < 0)
            {
                error = $"Точка {number}: высота не может быть отрицательной.";
                return false;
            }

            result.AddPoint(new RoutePoint(x, y, altitude));
        }

        mission = result;
        error = "";
        return true;
    }

    private void UpdateSummary()
    {
        if (Points.Count == 0)
        {
            SummaryText = "Точек: 0 · длина маршрута: 0 м";
            UpdatePolicyCheck();
            return;
        }

        bool allParsed = true;
        double distance = 0;
        var previous = new RoutePoint(0, 0, 0);

        for (int i = 0; i < Points.Count; i++)
        {
            RoutePointEditorViewModel row = Points[i];

            if (!TryParseNumber(row.X, out double x)
                || !TryParseNumber(row.Y, out double y)
                || !TryParseNumber(row.Altitude, out double altitude)
                || !double.IsFinite(x)
                || !double.IsFinite(y)
                || !double.IsFinite(altitude))
            {
                allParsed = false;
                break;
            }

            var current = new RoutePoint(x, y, altitude);
            distance += previous.DistanceTo(current);
            previous = current;
        }

        if (allParsed)
        {
            distance += previous.DistanceTo(new RoutePoint(0, 0, 0));
            SummaryText = $"Точек: {Points.Count} · длина маршрута: {distance:F0} м";
        }
        else
        {
            SummaryText = $"Точек: {Points.Count} · проверьте координаты";
        }

        UpdatePolicyCheck();
    }

    private void UpdatePolicyCheck()
    {
        if (Points.Count == 0)
        {
            PolicyText = $"Политика: лимит высоты {policy.MaxAltitude:F0} м, добавьте точки маршрута.";
            PolicyColor = MutedColor;
            return;
        }

        var probe = new Mission("Проверка", DateTimeOffset.Now, MissionPriority.Normal);

        for (int i = 0; i < Points.Count; i++)
        {
            RoutePointEditorViewModel row = Points[i];

            if (!TryParseNumber(row.X, out double x)
                || !TryParseNumber(row.Y, out double y)
                || !TryParseNumber(row.Altitude, out double altitude)
                || !double.IsFinite(x)
                || !double.IsFinite(y)
                || !double.IsFinite(altitude))
            {
                PolicyText = "Политика: проверьте координаты точек.";
                PolicyColor = MutedColor;
                return;
            }

            probe.AddPoint(new RoutePoint(x, y, altitude));
        }

        string? violation = null;

        foreach (RoutePoint point in probe.Points)
        {
            violation = policy.CheckPoint(point);

            if (violation is not null)
                break;
        }

        if (violation is not null)
        {
            PolicyText = $"Политика: {violation}.";
            PolicyColor = WarnColor;
        }
        else
        {
            PolicyText = $"Политика: точки маршрута допустимы (лимит высоты {policy.MaxAltitude:F0} м).";
            PolicyColor = GoodColor;
        }
    }

    private void SetStatus(string message, string color)
    {
        StatusMessage = message;
        StatusColor = color;
    }

    private static string FormatDeparture(DateTimeOffset value)
    {
        return value.ToString("dd.MM.yyyy HH:mm", RussianCulture);
    }

    private static string FormatNumber(double value)
    {
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static bool TryParseNumber(string? text, out double value)
    {
        string normalized = (text ?? "").Trim().Replace(',', '.');
        return double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryParseDeparture(string? text, out DateTimeOffset value)
    {
        string trimmed = (text ?? "").Trim();

        if (!DateTime.TryParseExact(
                trimmed,
                DepartureFormats,
                RussianCulture,
                DateTimeStyles.AssumeLocal,
                out DateTime parsed)
            && !DateTime.TryParse(trimmed, RussianCulture, DateTimeStyles.AssumeLocal, out parsed)
            && !DateTime.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out parsed))
        {
            value = default;
            return false;
        }

        DateTime local = parsed.Kind == DateTimeKind.Utc
            ? parsed.ToLocalTime()
            : DateTime.SpecifyKind(parsed, DateTimeKind.Local);

        value = new DateTimeOffset(local);
        return true;
    }

    private static string BuildFileName(string missionName)
    {
        char[] invalidChars = Path.GetInvalidFileNameChars();
        char[] chars = missionName
            .Select(ch => invalidChars.Contains(ch) ? '_' : ch)
            .ToArray();
        string baseName = new string(chars).Trim();

        if (baseName.Length == 0)
            baseName = "mission";

        return baseName + ".json";
    }
}
