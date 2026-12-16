using System.Globalization;
using Aeromonitoring.Domain;

namespace Aeromonitoring.Wpf;

public class MissionItemViewModel : ObservableObject
{
    private static readonly CultureInfo RussianCulture = CultureInfo.GetCultureInfo("ru-RU");

    public Mission Mission { get; }

    public MissionItemViewModel(Mission mission)
    {
        Mission = mission ?? throw new ArgumentNullException(nameof(mission));
    }

    public string Name => Mission.Name;

    public string PriorityName => Mission.Priority switch
    {
        MissionPriority.Low => "Низкий",
        MissionPriority.High => "Высокий",
        _ => "Обычный"
    };

    public string DepartureText => Mission.DepartureTime.ToString("dd.MM HH:mm", RussianCulture);

    public string Details
    {
        get
        {
            double distance = 0;
            var previous = new RoutePoint(0, 0, 0);

            foreach (RoutePoint point in Mission.Points)
            {
                distance += previous.DistanceTo(point);
                previous = point;
            }

            distance += previous.DistanceTo(new RoutePoint(0, 0, 0));

            return $"{Mission.Points.Count} точек · {distance:F0} м · {DepartureText} · {PriorityName}";
        }
    }
}
