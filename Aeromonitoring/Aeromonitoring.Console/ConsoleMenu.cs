using System.Globalization;
using Aeromonitoring.Application;
using Aeromonitoring.Domain;

namespace Aeromonitoring.ConsoleUi;

public class ConsoleMenu
{
    private readonly IDroneRepository droneRepository;
    private readonly IMissionRepository missionRepository;
    private readonly FlightService flightService;
    private readonly CommandService commandService;
    private readonly ICommandSigner signer;
    private readonly EnvironmentSimulator environmentSimulator;
    private readonly IIncidentJournal incidentJournal;
    private readonly User currentUser;

    public ConsoleMenu(
        IDroneRepository droneRepository,
        IMissionRepository missionRepository,
        FlightService flightService,
        CommandService commandService,
        ICommandSigner signer,
        EnvironmentSimulator environmentSimulator,
        IIncidentJournal incidentJournal,
        User currentUser)
    {
        if (droneRepository is null)
            throw new ArgumentNullException(nameof(droneRepository));

        if (missionRepository is null)
            throw new ArgumentNullException(nameof(missionRepository));

        if (flightService is null)
            throw new ArgumentNullException(nameof(flightService));

        if (commandService is null)
            throw new ArgumentNullException(nameof(commandService));

        if (signer is null)
            throw new ArgumentNullException(nameof(signer));

        if (environmentSimulator is null)
            throw new ArgumentNullException(nameof(environmentSimulator));

        if (incidentJournal is null)
            throw new ArgumentNullException(nameof(incidentJournal));

        if (currentUser is null)
            throw new ArgumentNullException(nameof(currentUser));

        this.droneRepository = droneRepository;
        this.missionRepository = missionRepository;
        this.flightService = flightService;
        this.commandService = commandService;
        this.signer = signer;
        this.environmentSimulator = environmentSimulator;
        this.incidentJournal = incidentJournal;
        this.currentUser = currentUser;
    }

    public void Run()
    {
        while (true)
        {
            Console.WriteLine();
            Console.WriteLine("=== Аэромониторинг ===");
            Console.WriteLine("1. Показать дронов");
            Console.WriteLine("2. Показать миссии");
            Console.WriteLine("3. Отправить команду");
            Console.WriteLine("4. Выполнить миссию");
            Console.WriteLine("5. Симулировать событие");
            Console.WriteLine("6. Показать журнал инцидентов");
            Console.WriteLine("7. Восстановить связь");
            Console.WriteLine("0. Выход");
            Console.Write("Выбор: ");

            string? choice = Console.ReadLine();

            switch (choice)
            {
                case "1":
                    ShowDrones();
                    break;

                case "2":
                    ShowMissions();
                    break;

                case "3":
                    SendCommand();
                    break;

                case "4":
                    ExecuteMission();
                    break;

                case "5":
                    SimulateEvent();
                    break;

                case "6":
                    ShowIncidents();
                    break;

                case "7":
                    RestoreConnection();
                    break;

                case "0":
                    return;

                default:
                    Console.WriteLine("Нет такого пункта.");
                    break;
            }
        }
    }

    private void ShowDrones()
    {
        IReadOnlyList<Drone> drones = droneRepository.GetAll();

        if (drones.Count == 0)
        {
            Console.WriteLine("Дронов нет.");
            return;
        }

        Console.WriteLine("Дроны:");

        for (int i = 0; i < drones.Count; i++)
        {
            Drone drone = drones[i];
            Console.WriteLine(
                $"{i + 1}. {drone.Name} | {GetTypeName(drone.Type)} | " +
                $"заряд {drone.Battery}% | {GetStateName(drone.State)} | " +
                $"связь: {GetChannelName(drone.Channel)} ({drone.SignalLevel}%) | " +
                $"позиция ({drone.Position.X:F0}; {drone.Position.Y:F0}; {drone.Position.Altitude:F0})");
        }
    }

    private void ShowMissions()
    {
        IReadOnlyList<Mission> missions = missionRepository.GetAll();

        if (missions.Count == 0)
        {
            Console.WriteLine("Миссий нет.");
            return;
        }

        Console.WriteLine("Миссии:");

        for (int i = 0; i < missions.Count; i++)
        {
            Mission mission = missions[i];
            Console.WriteLine($"{i + 1}. {mission.Name} — точек: {mission.Points.Count}");
        }
    }

    private void SendCommand()
    {
        Drone? drone = SelectDrone();

        if (drone is null)
            return;

        Console.WriteLine("Тип команды:");
        Console.WriteLine("1. Взлёт");
        Console.WriteLine("2. Посадка");
        Console.WriteLine("3. Возврат на базу");
        Console.WriteLine("4. Полёт в точку");

        int typeNumber = ReadInt("Выбор: ");

        CommandType type;
        double x = 0;
        double y = 0;
        double altitude = 0;

        switch (typeNumber)
        {
            case 1:
                type = CommandType.Takeoff;
                break;

            case 2:
                type = CommandType.Land;
                break;

            case 3:
                type = CommandType.ReturnToBase;
                break;

            case 4:
                type = CommandType.FlyTo;
                x = ReadDouble("X: ");
                y = ReadDouble("Y: ");
                altitude = ReadDouble("Высота: ");
                break;

            default:
                Console.WriteLine("Нет такого типа команды.");
                return;
        }

        DroneCommand command = CreateCommand(drone, type, x, y, altitude);

        ValidationResult result = commandService.Execute(currentUser, drone, command);

        if (!result.IsValid)
        {
            var incident = new Incident(
                DateTimeOffset.UtcNow,
                drone.Name,
                IncidentType.CommandRejected,
                result.Error);

            incidentJournal.Record(incident);
            Console.WriteLine($"Не выполнено: {result.Error}");
        }
        else
        {
            Console.WriteLine("Команда выполнена.");

            SimulationResult? lowBattery = environmentSimulator.CheckLowBattery(drone);

            if (lowBattery is not null)
                Console.WriteLine(lowBattery.Message);
        }
    }

    private void ExecuteMission()
    {
        Drone? drone = SelectDrone();

        if (drone is null)
            return;

        Mission? mission = SelectMission();

        if (mission is null)
            return;

        try
        {
            flightService.Fly(currentUser, drone, mission);
            Console.WriteLine("Миссия выполнена.");
        }
        catch (InvalidOperationException ex)
        {
            Console.WriteLine($"Миссия не выполнена: {ex.Message}");
        }
    }

    private void SimulateEvent()
    {
        Drone? drone = SelectDrone();

        if (drone is null)
            return;

        SimulationResult result = environmentSimulator.Simulate(drone);
        Console.WriteLine(result.Message);
    }

    private void ShowIncidents()
    {
        IReadOnlyList<Incident> incidents = incidentJournal.All;

        if (incidents.Count == 0)
        {
            Console.WriteLine("Инцидентов нет.");
            return;
        }

        Console.WriteLine($"Инциденты ({incidents.Count}):");

        for (int i = 0; i < incidents.Count; i++)
        {
            Console.WriteLine($"{i + 1}. {incidents[i]}");
        }
    }

    private void RestoreConnection()
    {
        Drone? drone = SelectDrone();

        if (drone is null)
            return;

        if (drone.Channel == ChannelState.Normal)
        {
            Console.WriteLine("Связь уже в норме.");
            return;
        }

        SimulationResult result = environmentSimulator.RestoreConnection(drone);
        Console.WriteLine(result.Message);
    }

    private DroneCommand CreateCommand(
        Drone drone,
        CommandType type,
        double x,
        double y,
        double altitude)
    {
        var unsigned = new DroneCommand(
            type,
            drone.Name,
            x,
            y,
            altitude,
            DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            Guid.NewGuid().ToString("N"),
            "");

        return unsigned.WithSignature(signer.Sign(unsigned));
    }

    private Drone? SelectDrone()
    {
        IReadOnlyList<Drone> drones = droneRepository.GetAll();

        if (drones.Count == 0)
        {
            Console.WriteLine("Дронов нет.");
            return null;
        }

        ShowDrones();
        int number = ReadInt("Номер дрона: ");

        if (number < 1 || number > drones.Count)
        {
            Console.WriteLine("Нет такого номера.");
            return null;
        }

        return drones[number - 1];
    }

    private Mission? SelectMission()
    {
        IReadOnlyList<Mission> missions = missionRepository.GetAll();

        if (missions.Count == 0)
        {
            Console.WriteLine("Миссий нет.");
            return null;
        }

        ShowMissions();
        int number = ReadInt("Номер миссии: ");

        if (number < 1 || number > missions.Count)
        {
            Console.WriteLine("Нет такого номера.");
            return null;
        }

        return missions[number - 1];
    }

    private static int ReadInt(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            string? input = Console.ReadLine();

            if (int.TryParse(input, out int value))
                return value;

            Console.WriteLine("Введите целое число.");
        }
    }

    private static double ReadDouble(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            string? input = Console.ReadLine();

            if (input is not null)
                input = input.Replace(',', '.');

            if (double.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                return value;

            Console.WriteLine("Введите число. Дробная часть — через точку или запятую.");
        }
    }

    private static string GetTypeName(DroneType type)
    {
        return type switch
        {
            DroneType.Multirotor => "мультикоптер",
            DroneType.FixedWing => "самолёт",
            DroneType.Vtol => "конвертоплан",
            _ => type.ToString()
        };
    }

    private static string GetStateName(DroneState state)
    {
        return state switch
        {
            DroneState.OnBase => "на базе",
            DroneState.Flying => "в полёте",
            DroneState.Returning => "возвращается",
            DroneState.Charging => "заряжается",
            DroneState.Failed => "отказ",
            _ => state.ToString()
        };
    }

    private static string GetChannelName(ChannelState channel)
    {
        return channel switch
        {
            ChannelState.Normal => "норма",
            ChannelState.Interference => "помехи",
            ChannelState.Lost => "нет связи",
            _ => channel.ToString()
        };
    }
}