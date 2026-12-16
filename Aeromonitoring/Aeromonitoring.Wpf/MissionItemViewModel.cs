using Aeromonitoring.Domain;

namespace Aeromonitoring.Wpf;

public class MissionItemViewModel : ObservableObject
{
    public Mission Mission { get; }

    public MissionItemViewModel(Mission mission)
    {
        Mission = mission ?? throw new ArgumentNullException(nameof(mission));
    }

    public string Name => Mission.Name;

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

            return $"{Mission.Points.Count} точек · {distance:F0} м";
        }
    }
}
