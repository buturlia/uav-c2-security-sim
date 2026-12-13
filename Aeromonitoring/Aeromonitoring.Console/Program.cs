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

Console.WriteLine($"Данные для подписи: {command.GetSignedData()}");
Console.WriteLine($"Подпись: {command.Signature}");
Console.WriteLine($"Проверка: {signer.Verify(command)}");

var tampered = new DroneCommand(
    command.Type,
    command.DroneName,
    command.X + 1,
    command.Y,
    command.Altitude,
    command.Timestamp,
    command.Nonce,
    command.Signature);

Console.WriteLine($"Подделка: {signer.Verify(tampered)}");