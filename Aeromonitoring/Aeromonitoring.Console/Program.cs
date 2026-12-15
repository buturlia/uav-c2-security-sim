using Aeromonitoring.Application;
using Aeromonitoring.ConsoleUi;
using Aeromonitoring.Domain;
using Aeromonitoring.Infrastructure;

var journal = new ConsoleJournal();

var policy = new SafetyPolicy(
    maxAltitude: 120,
    maxFlightTimeMinutes: 30,
    minBatteryPercent: 20,
    minSignalLevel: 30,
    forbiddenZones: new[]
    {
        new GeoZone("Зона аэропорта", 300, 0, 40, true)
    });

var currentUser = new User("Оператор", UserRole.Operator);

var flightService = new FlightService(journal, policy);
var incidentJournal = new InMemoryIncidentJournal(journal);
var environmentSimulator = new EnvironmentSimulator(incidentJournal, journal, flightService);

var drones = new List<Drone>
{
    new Drone("Мультикоптер-1", DroneType.Multirotor, 80),
    new Drone("Мультикоптер-2", DroneType.Multirotor, 60)
};

IDroneRepository droneRepository = new InMemoryDroneRepository(drones);

var missions = new List<Mission>();

var powerLineMission = new Mission("Облёт ЛЭП");
powerLineMission.AddPoint(new RoutePoint(0, 0, 50));
powerLineMission.AddPoint(new RoutePoint(100, 0, 50));
powerLineMission.AddPoint(new RoutePoint(200, 0, 50));
missions.Add(powerLineMission);

var bridgeMission = new Mission("Осмотр моста");
bridgeMission.AddPoint(new RoutePoint(50, 100, 40));
bridgeMission.AddPoint(new RoutePoint(150, 100, 40));
missions.Add(bridgeMission);

IMissionRepository missionRepository = new InMemoryMissionRepository(missions);

ICommandSigner signer = new CommandSigner("Aeromonitoring-Secret-Key-2026-ChangeMe");
var nonceStore = new InMemoryNonceStore(TimeSpan.FromMinutes(5));

var validator = new SignatureValidator(signer);
validator
    .SetNext(new FreshnessValidator(TimeSpan.FromMinutes(5)))
    .SetNext(new ReplayValidator(nonceStore));

var commandService = new CommandService(validator, journal, policy);

var menu = new ConsoleMenu(
    droneRepository,
    missionRepository,
    flightService,
    commandService,
    signer,
    environmentSimulator,
    incidentJournal,
    currentUser);

menu.Run();