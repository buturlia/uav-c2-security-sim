using Aeromonitoring.Application;
using Aeromonitoring.Domain;
using Aeromonitoring.Infrastructure;

namespace Aeromonitoring.Tests;

public class CommandServiceTests
{
    private const string Secret = "test-secret";

    [Fact]
    public void Execute_ValidCommand_TakesOff()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor);
        var (service, signer) = CreateService();
        DroneCommand command = TestCommands.Signed(signer, CommandType.Takeoff, drone.Name);

        ValidationResult result = service.Execute(drone, command);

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

        ValidationResult result = service.Execute(drone, command);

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

        ValidationResult result = service.Execute(drone, command);

        Assert.False(result.IsValid);
        Assert.Contains("устарела", result.Error);
    }

    [Fact]
    public void Execute_RepeatedCommand_Rejects()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor);
        var (service, signer) = CreateService();
        DroneCommand command = TestCommands.Signed(signer, CommandType.Takeoff, drone.Name);

        ValidationResult first = service.Execute(drone, command);
        ValidationResult second = service.Execute(drone, command);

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

        ValidationResult result = service.Execute(drone, command);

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

        ValidationResult result = service.Execute(drone, command);

        Assert.False(result.IsValid);
        Assert.Contains("другому дрону", result.Error);
    }

    private static (CommandService Service, CommandSigner Signer) CreateService()
    {
        var signer = new CommandSigner(Secret);
        var nonceStore = new InMemoryNonceStore(TimeSpan.FromMinutes(5));

        var validator = new SignatureValidator(signer);
        validator
            .SetNext(new FreshnessValidator(TimeSpan.FromMinutes(5)))
            .SetNext(new ReplayValidator(nonceStore));

        return (new CommandService(validator, new ListJournal()), signer);
    }
}