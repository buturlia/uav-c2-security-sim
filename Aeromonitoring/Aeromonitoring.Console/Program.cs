using Aeromonitoring.Domain;

var drone = new Drone("Мультикоптер-1", DroneType.Multirotor, 80);

Console.WriteLine($"{drone.Name}: тип {drone.Type}, состояние {drone.State}, заряд {drone.Battery}%");

drone.StartFlight();
Console.WriteLine($"Вылет: {drone.State}");

drone.ReturnToBase();
Console.WriteLine($"Возврат: {drone.State}");

drone.Land();
Console.WriteLine($"Посадка: {drone.State}");