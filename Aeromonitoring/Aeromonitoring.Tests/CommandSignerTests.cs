using Aeromonitoring.Domain;
using Aeromonitoring.Infrastructure;

namespace Aeromonitoring.Tests;

public class CommandSignerTests
{
    private const string Secret = "test-secret";

    [Fact]
    public void Sign_ThenVerify_ReturnsTrue()
    {
        var signer = new CommandSigner(Secret);
        DroneCommand command = TestCommands.Signed(signer, CommandType.Takeoff, "Дрон-1");

        Assert.True(signer.Verify(command));
    }

    [Fact]
    public void Verify_TamperedCommand_ReturnsFalse()
    {
        var signer = new CommandSigner(Secret);
        DroneCommand command = TestCommands.Signed(
            signer,
            CommandType.FlyTo,
            "Дрон-1",
            x: 10);

        var tampered = new DroneCommand(
            command.Type,
            command.DroneName,
            20,
            command.Y,
            command.Altitude,
            command.Timestamp,
            command.Nonce,
            command.Signature);

        Assert.False(signer.Verify(tampered));
    }

    [Fact]
    public void Verify_EmptySignature_ReturnsFalse()
    {
        var signer = new CommandSigner(Secret);
        DroneCommand command = TestCommands.Signed(signer, CommandType.Takeoff, "Дрон-1");

        Assert.False(signer.Verify(command.WithSignature("")));
    }
}