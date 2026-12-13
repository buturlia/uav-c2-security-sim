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

DroneCommand CreateCommand(long timestamp)
{
    var unsigned = new DroneCommand(
        CommandType.FlyTo,
        "Мультикоптер-1",
        100, 0, 50,
        timestamp,
        Guid.NewGuid().ToString("N"),
        "");

    return unsigned.WithSignature(signer.Sign(unsigned));
}

void Check(string title, DroneCommand command)
{
    ValidationResult result = validator.Validate(command);
    Console.WriteLine(result.IsValid
        ? $"{title}: команда принята"
        : $"{title}: отклонена — {result.Error}");
}

var command = CreateCommand(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
Check("Новая команда", command);
Check("Повтор той же команды", command);

var stale = CreateCommand(DateTimeOffset.UtcNow.AddMinutes(-10).ToUnixTimeSeconds());
Check("Старая команда", stale);

var tampered = new DroneCommand(
    command.Type,
    command.DroneName,
    command.X + 1,
    command.Y,
    command.Altitude,
    command.Timestamp,
    command.Nonce,
    command.Signature);
Check("Подделка", tampered);