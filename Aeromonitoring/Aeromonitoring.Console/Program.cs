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

var unsigned = new DroneCommand(
    CommandType.FlyTo,
    "Мультикоптер-1",
    100, 0, 50,
    DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
    Guid.NewGuid().ToString("N"),
    "");

string signature = signer.Sign(unsigned);
var command = unsigned.WithSignature(signature);

var tampered = new DroneCommand(
    command.Type,
    command.DroneName,
    command.X + 1,
    command.Y,
    command.Altitude,
    command.Timestamp,
    command.Nonce,
    command.Signature);

var validator = new SignatureValidator(signer);

ValidationResult validResult = validator.Validate(command);
Console.WriteLine(validResult.IsValid
    ? "Команда прошла проверку подписи"
    : $"Команда отклонена: {validResult.Error}");

ValidationResult fakeResult = validator.Validate(tampered);
Console.WriteLine(fakeResult.IsValid
    ? "Подделка прошла проверку"
    : $"Подделка отклонена: {fakeResult.Error}");