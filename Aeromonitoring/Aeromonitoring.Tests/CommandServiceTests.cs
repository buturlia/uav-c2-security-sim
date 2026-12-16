using Aeromonitoring.Application;
using Aeromonitoring.Domain;
using Aeromonitoring.Infrastructure;

namespace Aeromonitoring.Tests;

public class CommandServiceTests
{
    private const string Secret = "test-secret";

    private static readonly User Operator = new("Оператор", UserRole.Operator);
    private static readonly User Admin = new("Администратор", UserRole.Admin);

    [Fact]
    public void Execute_ValidCommand_TakesOff()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor);
        var (service, signer) = CreateService();
        DroneCommand command = TestCommands.Signed(signer, CommandType.Takeoff, drone.Name);

        ValidationResult result = service.Execute(Operator, drone, command);

        Assert.True(result.IsValid);
        Assert.Equal(DroneState.Flying, drone.State);
    }

    [Fact]
    public void Execute_WrongSignature_Rejects()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor);
        var (service, _) = CreateService();
        var otherSigner = new CommandSigner("other-secret");
        DroneCommand command = TestCommands.Signed(
            otherSigner,
            CommandType.Takeoff,
            drone.Name);

        ValidationResult result = service.Execute(Operator, drone, command);

        Assert.False(result.IsValid);
        Assert.Contains("подпись", result.Error);
        Assert.Equal(DroneState.OnBase, drone.State);
    }

    [Fact]
    public void Execute_ExpiredCommand_Rejects()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor);
        var (service, signer) = CreateService();
        long timestamp = DateTimeOffset.UtcNow.AddMinutes(-10).ToUnixTimeSeconds();
        DroneCommand command = TestCommands.Signed(
            signer,
            CommandType.Takeoff,
            drone.Name,
            timestamp);

        ValidationResult result = service.Execute(Operator, drone, command);

        Assert.False(result.IsValid);
        Assert.Contains("устарела", result.Error);
    }

    [Fact]
    public void Execute_RepeatedCommand_Rejects()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor);
        var (service, signer) = CreateService();
        DroneCommand command = TestCommands.Signed(signer, CommandType.Takeoff, drone.Name);

        ValidationResult first = service.Execute(Operator, drone, command);
        ValidationResult second = service.Execute(Operator, drone, command);

        Assert.True(first.IsValid);
        Assert.False(second.IsValid);
        Assert.Contains("повтор", second.Error);
    }

    [Fact]
    public void Execute_NoConnection_Rejects()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor);
        drone.SetChannel(ChannelState.Lost, 0);
        var (service, signer) = CreateService();
        DroneCommand command = TestCommands.Signed(signer, CommandType.Takeoff, drone.Name);

        ValidationResult result = service.Execute(Operator, drone, command);

        Assert.False(result.IsValid);
        Assert.Contains("Нет связи", result.Error);
        Assert.Equal(DroneState.OnBase, drone.State);
    }

    [Fact]
    public void Execute_CommandForAnotherDrone_Rejects()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor);
        var (service, signer) = CreateService();
        DroneCommand command = TestCommands.Signed(
            signer,
            CommandType.Takeoff,
            "Дрон-2");

        ValidationResult result = service.Execute(Operator, drone, command);

        Assert.False(result.IsValid);
        Assert.Contains("другому дрону", result.Error);
    }

    [Fact]
    public void Execute_Admin_Rejects()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor);
        var (service, signer) = CreateService();
        DroneCommand command = TestCommands.Signed(signer, CommandType.Takeoff, drone.Name);

        ValidationResult result = service.Execute(Admin, drone, command);

        Assert.False(result.IsValid);
        Assert.Contains("только оператор", result.Error);
        Assert.Equal(DroneState.OnBase, drone.State);
    }

    [Fact]
    public void Execute_AltitudeAboveLimit_Rejects()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor);
        var (service, signer) = CreateService();
        DroneCommand command = TestCommands.Signed(
            signer,
            CommandType.FlyTo,
            drone.Name,
            altitude: 150);

        ValidationResult result = service.Execute(Operator, drone, command);

        Assert.False(result.IsValid);
        Assert.Contains("превышает лимит", result.Error);
    }

    [Fact]
    public void Execute_ForbiddenZone_Rejects()
    {
        var policy = new SafetyPolicy(
            forbiddenZones: new[]
            {
                new GeoZone("Зона аэропорта", 300, 0, 40, true)
            });

        var drone = new Drone("Дрон-1", DroneType.Multirotor);
        var (service, signer) = CreateService(policy);
        DroneCommand command = TestCommands.Signed(
            signer,
            CommandType.FlyTo,
            drone.Name,
            x: 300,
            altitude: 50);

        ValidationResult result = service.Execute(Operator, drone, command);

        Assert.False(result.IsValid);
        Assert.Contains("запрещённую зону", result.Error);
    }

    [Fact]
    public void Execute_LowBatteryTakeoff_Rejects()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 10);
        var (service, signer) = CreateService();
        DroneCommand command = TestCommands.Signed(signer, CommandType.Takeoff, drone.Name);

        ValidationResult result = service.Execute(Operator, drone, command);

        Assert.False(result.IsValid);
        Assert.Contains("не выше порога", result.Error);
        Assert.Equal(DroneState.OnBase, drone.State);
    }

    [Fact]
    public void Execute_LowBatteryReturnToBase_Allowed()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 10);
        drone.StartFlight();
        drone.MoveTo(new RoutePoint(100, 0, 0));

        var (service, signer) = CreateService();
        DroneCommand command = TestCommands.Signed(
            signer,
            CommandType.ReturnToBase,
            drone.Name);

        ValidationResult result = service.Execute(Operator, drone, command);

        Assert.True(result.IsValid);
        Assert.Equal(DroneState.OnBase, drone.State);
        Assert.Equal(10, drone.Battery);
        Assert.Equal(9.83, drone.BatteryLevel, 2);
    }

    private static (CommandService Service, CommandSigner Signer) CreateService(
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
            new ListJournal(),
            policy ?? new SafetyPolicy());

        return (service, signer);
    }
}