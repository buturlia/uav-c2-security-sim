using System.Globalization;

namespace Aeromonitoring.Domain;

public class DroneCommand
{
    public CommandType Type { get; }
    public string DroneName { get; }
    public double X { get; }
    public double Y { get; }
    public double Altitude { get; }
    public long Timestamp { get; }
    public string Nonce { get; }
    public string Signature { get; }

    public DroneCommand(
        CommandType type,
        string droneName,
        double x,
        double y,
        double altitude,
        long timestamp,
        string nonce,
        string signature)
    {
        if (string.IsNullOrWhiteSpace(droneName))
            throw new ArgumentException("Имя дрона не может быть пустым", nameof(droneName));

        if (string.IsNullOrWhiteSpace(nonce))
            throw new ArgumentException("Nonce не может быть пустым", nameof(nonce));

        Type = type;
        DroneName = droneName;
        X = x;
        Y = y;
        Altitude = altitude;
        Timestamp = timestamp;
        Nonce = nonce;
        Signature = signature;
    }

    public string GetSignedData()
    {
        return string.Join("|",
            DroneName,
            Type.ToString(),
            X.ToString("R", CultureInfo.InvariantCulture),
            Y.ToString("R", CultureInfo.InvariantCulture),
            Altitude.ToString("R", CultureInfo.InvariantCulture),
            Timestamp.ToString(CultureInfo.InvariantCulture),
            Nonce);
    }

    public DroneCommand WithSignature(string signature)
    {
        return new DroneCommand(Type, DroneName, X, Y, Altitude, Timestamp, Nonce, signature);
    }
}