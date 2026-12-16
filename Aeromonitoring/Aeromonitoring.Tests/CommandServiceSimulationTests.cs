using Aeromonitoring.Application;
using Aeromonitoring.Domain;
using Aeromonitoring.Infrastructure;

namespace Aeromonitoring.Tests;

public class CommandServiceSimulationTests
{
    private const string Secret = "test-secret";

    private static readonly User Operator = new("Оператор", UserRole.Operator);

    [Fact]
    public void Execute_FlyTo_ConsumesBatteryByFlightTime()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 100, PayloadType.Camera);
        drone.StartFlight();
        var journal = new ListJournal();
        var (service, signer) = CreateService(journal);
        DroneCommand command = TestCommands.Signed(
            signer,
            CommandType.FlyTo,
            drone.Name,
            x: 900,
            y: 0,
            altitude: 0);

        ValidationResult result = service.Execute(Operator, drone, command);

        Assert.True(result.IsValid);
        Assert.Equal(DroneState.Flying, drone.State);
        Assert.Equal(900, drone.Position.X, 3);
        Assert.Equal(98.5, drone.BatteryLevel, 3);
        Assert.Equal(99, drone.Battery);
        Assert.Contains(journal.Messages, message => message.Contains("расход"));
        Assert.Contains(journal.Messages, message => message.Contains("заряд 99%"));
    }

    [Fact]
    public void Execute_FlyTo_ConsumptionDependsOnTypeAndPayload()
    {
        var drone = new Drone("Самолёт-1", DroneType.FixedWing, 100, PayloadType.ThermalImager);
        drone.StartFlight();
        var (service, signer) = CreateService();
        DroneCommand command = TestCommands.Signed(
            signer,
            CommandType.FlyTo,
            drone.Name,
            x: 9000,
            y: 0,
            altitude: 0);

        ValidationResult result = service.Execute(Operator, drone, command);

        Assert.True(result.IsValid);
        Assert.Equal(9000, drone.Position.X, 3);
        Assert.Equal(96.1, drone.BatteryLevel, 3);
    }

    [Fact]
    public void Execute_ReturnToBase_ConsumesBatteryByFlightTime()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 50, PayloadType.Camera);
        drone.StartFlight();
        drone.MoveTo(new RoutePoint(900, 0, 0));
        var (service, signer) = CreateService();
        DroneCommand command = TestCommands.Signed(
            signer,
            CommandType.ReturnToBase,
            drone.Name);

        ValidationResult result = service.Execute(Operator, drone, command);

        Assert.True(result.IsValid);
        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Equal(0, drone.Position.X);
        Assert.Equal(48.5, drone.BatteryLevel, 3);
    }

    [Fact]
    public void Execute_FlyTo_NotEnoughBattery_RejectedAndNotApplied()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 50, PayloadType.Camera);
        drone.StartFlight();
        var journal = new ListJournal();
        var (service, signer) = CreateService(journal);
        DroneCommand command = TestCommands.Signed(
            signer,
            CommandType.FlyTo,
            drone.Name,
            x: 36000,
            y: 0,
            altitude: 0);

        ValidationResult result = service.Execute(Operator, drone, command);

        Assert.False(result.IsValid);
        Assert.Contains("Недостаточно заряда", result.Error);
        Assert.Contains("нужно 60%", result.Error);
        Assert.Contains("есть 50%", result.Error);
        Assert.Equal(50, drone.BatteryLevel, 3);
        Assert.Equal(0, drone.Position.X, 3);
        Assert.Equal(DroneState.Flying, drone.State);
        Assert.Contains(journal.Messages, message => message.Contains("не выполнена"));
    }

    [Fact]
    public void Execute_FlyTo_WhileReturning_Rejected()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 80, PayloadType.Camera);
        drone.StartFlight();
        drone.ReturnToBase();
        var (service, signer) = CreateService();
        DroneCommand command = TestCommands.Signed(
            signer,
            CommandType.FlyTo,
            drone.Name,
            x: 900,
            y: 0,
            altitude: 50);

        ValidationResult result = service.Execute(Operator, drone, command);

        Assert.False(result.IsValid);
        Assert.Contains("только в полёте", result.Error);
        Assert.Equal(DroneState.Returning, drone.State);
        Assert.Equal(0, drone.Position.X, 3);
        Assert.Equal(80, drone.BatteryLevel, 3);
    }

    [Fact]
    public void Execute_Takeoff_BatteryJustAboveThreshold_Allowed()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 21, PayloadType.Camera);
        drone.SpendBattery(0.6);
        Assert.Equal(20, drone.Battery);
        var (service, signer) = CreateService();
        DroneCommand command = TestCommands.Signed(signer, CommandType.Takeoff, drone.Name);

        ValidationResult result = service.Execute(Operator, drone, command);

        Assert.True(result.IsValid);
        Assert.Equal(DroneState.Flying, drone.State);
    }

    [Fact]
    public void Execute_Takeoff_BatteryBelowThreshold_RejectedWithActualLevel()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 21, PayloadType.Camera);
        drone.SpendBattery(1.5);
        Assert.Equal(19.5, drone.BatteryLevel, 3);
        var journal = new ListJournal();
        var (service, signer) = CreateService(journal);
        DroneCommand command = TestCommands.Signed(signer, CommandType.Takeoff, drone.Name);

        ValidationResult result = service.Execute(Operator, drone, command);

        Assert.False(result.IsValid);
        Assert.Contains("не выше порога", result.Error);
        Assert.Contains("19", result.Error);
        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Contains(journal.Messages, message => message.Contains("команда отклонена"));
    }

    private static (CommandService Service, CommandSigner Signer) CreateService(
        ListJournal? journal = null,
        SafetyPolicy? policy = null)
    {
        var signer = new CommandSigner(Secret);
        var nonceStore = new InMemoryNonceStore(TimeSpan.FromMinutes(5));

        var validator = new SignatureValidator(signer);
        validator
            .SetNext(new FreshnessValidator(TimeSpan.FromMinutes(5)))
            .SetNext(new ReplayValidator(nonceStore));

        var service = new CommandService(
            validator,
            journal ?? new ListJournal(),
            policy ?? new SafetyPolicy());

        return (service, signer);
    }
}
