using Aeromonitoring.Application;
using Aeromonitoring.Domain;
using Aeromonitoring.Infrastructure;

var journal = new ConsoleJournal();
var flightService = new FlightService(journal);

var drone = new Drone("Мультикоптер-1", DroneType.Multirotor, 80);

var mission = new Mission("Облёт ЛЭП");
mission.AddPoint(new RoutePoint(0, 0, 50));
mission.AddPoint(new RoutePoint(100, 0, 50));
mission.AddPoint(new RoutePoint(200, 0, 50));

flightService.Fly(drone, mission);

ICommandSigner signer = new CommandSigner("Aeromonitoring-Secret-Key-2026-ChangeMe");
var nonceStore = new InMemoryNonceStore(TimeSpan.FromMinutes(5));

var validator = new SignatureValidator(signer);
validator
    .SetNext(new FreshnessValidator(TimeSpan.FromMinutes(5)))
    .SetNext(new ReplayValidator(nonceStore));

var commandService = new CommandService(validator, journal);

DroneCommand CreateCommand(CommandType type, double x, double y, double altitude, long? timestamp = null)
{
    var unsigned = new DroneCommand(
        type,
        drone.Name,
        x, y, altitude,
        timestamp ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        Guid.NewGuid().ToString("N"),
        "");

    return unsigned.WithSignature(signer.Sign(unsigned));
}

var takeoff = CreateCommand(CommandType.Takeoff, 0, 0, 0);
commandService.Execute(drone, takeoff);

var fly = CreateCommand(CommandType.FlyTo, 100, 0, 50);
commandService.Execute(drone, fly);

var back = CreateCommand(CommandType.ReturnToBase, 0, 0, 0);
commandService.Execute(drone, back);

Console.WriteLine("--- Повтор команды полёта ---");
commandService.Execute(drone, fly);

Console.WriteLine("--- Подделка ---");
var tampered = new DroneCommand(
    fly.Type,
    fly.DroneName,
    fly.X + 1,
    fly.Y,
    fly.Altitude,
    fly.Timestamp,
    fly.Nonce,
    fly.Signature);
commandService.Execute(drone, tampered);

Console.WriteLine("--- Устаревшая команда ---");
var stale = CreateCommand(
    CommandType.Takeoff,
    0, 0, 0,
    DateTimeOffset.UtcNow.AddMinutes(-10).ToUnixTimeSeconds());
commandService.Execute(drone, stale);