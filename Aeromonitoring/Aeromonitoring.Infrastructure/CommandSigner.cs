using System.Security.Cryptography;
using System.Text;
using Aeromonitoring.Application;
using Aeromonitoring.Domain;

namespace Aeromonitoring.Infrastructure;

public class CommandSigner : ICommandSigner
{
    private readonly byte[] key;

    public CommandSigner(string secret)
    {
        if (string.IsNullOrWhiteSpace(secret))
            throw new ArgumentException("Секретный ключ не может быть пустым", nameof(secret));

        key = Encoding.UTF8.GetBytes(secret);
    }

    public string Sign(DroneCommand command)
    {
        if (command is null)
            throw new ArgumentNullException(nameof(command));

        string data = command.GetSignedData();
        byte[] dataBytes = Encoding.UTF8.GetBytes(data);

        using var hmac = new HMACSHA256(key);
        byte[] hash = hmac.ComputeHash(dataBytes);

        return Convert.ToHexString(hash);
    }

    public bool Verify(DroneCommand command)
    {
        if (command is null)
            throw new ArgumentNullException(nameof(command));

        if (string.IsNullOrWhiteSpace(command.Signature))
            return false;

        byte[] expected;
        byte[] actual;

        try
        {
            expected = Convert.FromHexString(Sign(command));
            actual = Convert.FromHexString(command.Signature);
        }
        catch (FormatException)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }
}