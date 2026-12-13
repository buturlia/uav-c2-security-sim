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

var command = new DroneCommand(
    CommandType.FlyTo,
    "Мультикоптер-1",
    100, 0, 50,
    DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
    Guid.NewGuid().ToString("N"),
    "");

Console.WriteLine($"Данные для подписи: {command.GetSignedData()}");