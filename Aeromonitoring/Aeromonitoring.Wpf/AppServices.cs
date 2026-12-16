using System.Diagnostics;
using Aeromonitoring.Application;
using Aeromonitoring.Domain;
using Aeromonitoring.Infrastructure;

namespace Aeromonitoring.Wpf;

public static class AppServices
{
    public static MainViewModel CreateMainViewModel()
    {
        var journal = new DebugJournal();

        var policy = new SafetyPolicy(
            maxAltitude: 120,
            maxFlightTimeMinutes: 30,
            minBatteryPercent: 20,
            minSignalLevel: 30,
            forbiddenZones: new[]
            {
                new GeoZone("Аэропорт", 330, 60, 50, true),
                new GeoZone("Больница", 140, -50, 35, true)
            });

        var currentUser = new User("Оператор", UserRole.Operator);

        var drones = new List<Drone>
        {
            new Drone("Мультикоптер-1", DroneType.Multirotor, 92),
            new Drone("Мультикоптер-2", DroneType.Multirotor, 64),
            new Drone("Самолёт-1", DroneType.FixedWing, 78),
            new Drone("ВТОЛ-1", DroneType.Vtol, 41)
        };

        IDroneRepository droneRepository = new InMemoryDroneRepository(drones);

        DateTimeOffset now = DateTimeOffset.Now;

        var powerLineMission = new Mission("Облёт ЛЭП", now.AddMinutes(20), MissionPriority.High);
        powerLineMission.AddPoint(new RoutePoint(60, 40, 50));
        powerLineMission.AddPoint(new RoutePoint(160, 40, 60));
        powerLineMission.AddPoint(new RoutePoint(260, 40, 50));

        var bridgeMission = new Mission("Осмотр моста", now.AddMinutes(45), MissionPriority.Normal);
        bridgeMission.AddPoint(new RoutePoint(80, 150, 45));
        bridgeMission.AddPoint(new RoutePoint(180, 140, 55));
        bridgeMission.AddPoint(new RoutePoint(260, 120, 45));

        var perimeterMission = new Mission("Периметр базы", now.AddHours(1).AddMinutes(15), MissionPriority.Low);
        perimeterMission.AddPoint(new RoutePoint(-40, 70, 30));
        perimeterMission.AddPoint(new RoutePoint(50, 130, 45));
        perimeterMission.AddPoint(new RoutePoint(130, 30, 35));

        var forestMission = new Mission("Лесной массив", now.AddHours(2), MissionPriority.High);
        forestMission.AddPoint(new RoutePoint(200, -40, 70));
        forestMission.AddPoint(new RoutePoint(300, 0, 80));
        forestMission.AddPoint(new RoutePoint(250, 80, 60));

        IMissionRepository missionRepository = new InMemoryMissionRepository(
            new[] { powerLineMission, bridgeMission, perimeterMission, forestMission });

        IMissionSerializer missionSerializer = new MissionJsonSerializer();

        var flightService = new FlightService(journal, policy);
        var incidentJournal = new InMemoryIncidentJournal(journal);
        var environmentSimulator = new EnvironmentSimulator(incidentJournal, journal, flightService);

        ICommandSigner signer = new CommandSigner("Aeromonitoring-Secret-Key-2026-ChangeMe");
        var nonceStore = new InMemoryNonceStore(TimeSpan.FromMinutes(5));

        var validator = new SignatureValidator(signer);
        validator
            .SetNext(new FreshnessValidator(TimeSpan.FromMinutes(5)))
            .SetNext(new ReplayValidator(nonceStore));

        var commandService = new CommandService(validator, journal, policy);

        return new MainViewModel(
            droneRepository,
            missionRepository,
            missionSerializer,
            flightService,
            commandService,
            signer,
            environmentSimulator,
            incidentJournal,
            policy,
            currentUser);
    }

    private class DebugJournal : IJournal
    {
        public void Write(string message)
        {
            Debug.WriteLine(message);
        }
    }
}
