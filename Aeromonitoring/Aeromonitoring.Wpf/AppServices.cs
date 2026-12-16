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
                new GeoZone("Аэропорт", 9000, 1800, 1800, true),
                new GeoZone("Больница", 3200, -1400, 700, true)
            });

        var currentUser = new User("Оператор", UserRole.Operator);

        var drones = new List<Drone>
        {
            new Drone("Мультикоптер-1", DroneType.Multirotor, 92, PayloadType.Camera),
            new Drone("Мультикоптер-2", DroneType.Multirotor, 64, PayloadType.ThermalImager),
            new Drone("Самолёт-1", DroneType.FixedWing, 78, PayloadType.Camera),
            new Drone("ВТОЛ-1", DroneType.Vtol, 41, PayloadType.Sensor)
        };

        IDroneRepository droneRepository = new InMemoryDroneRepository(drones);

        DateTimeOffset now = DateTimeOffset.Now;

        var powerLineMission = new Mission("Облёт ЛЭП", now.AddMinutes(20), MissionPriority.High);
        powerLineMission.AddPoint(new RoutePoint(1500, 2500, 50));
        powerLineMission.AddPoint(new RoutePoint(4500, 3000, 60));
        powerLineMission.AddPoint(new RoutePoint(7500, 3600, 50));

        var bridgeMission = new Mission("Осмотр моста", now.AddMinutes(45), MissionPriority.Normal);
        bridgeMission.AddPoint(new RoutePoint(2500, 2800, 45));
        bridgeMission.AddPoint(new RoutePoint(5000, 4200, 55));
        bridgeMission.AddPoint(new RoutePoint(7200, 5300, 45));

        var perimeterMission = new Mission("Периметр базы", now.AddHours(1).AddMinutes(15), MissionPriority.Low);
        perimeterMission.AddPoint(new RoutePoint(-1400, 900, 30));
        perimeterMission.AddPoint(new RoutePoint(200, 2400, 45));
        perimeterMission.AddPoint(new RoutePoint(1800, 700, 35));

        var forestMission = new Mission("Лесной массив", now.AddHours(2), MissionPriority.High);
        forestMission.AddPoint(new RoutePoint(5200, -1200, 70));
        forestMission.AddPoint(new RoutePoint(8600, -2300, 80));
        forestMission.AddPoint(new RoutePoint(6500, 1700, 60));

        IMissionRepository missionRepository = new InMemoryMissionRepository(
            new[] { powerLineMission, bridgeMission, perimeterMission, forestMission });

        IMissionSerializer missionSerializer = new MissionJsonSerializer();

        var settings = new SimulationSettings();
        var clock = new SimulationClock(timeMultiplier: settings.TimeMultiplier);

        var flightService = new FlightService(journal, policy);
        var incidentJournal = new InMemoryIncidentJournal(journal);
        var environmentSimulator = new EnvironmentSimulator(
            incidentJournal,
            journal,
            flightService,
            random: null,
            timeProvider: clock,
            policy: policy);

        var fleetSimulation = new FleetSimulation(
            droneRepository,
            flightService,
            environmentSimulator,
            journal,
            settings,
            clock: clock);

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
            fleetSimulation,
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
