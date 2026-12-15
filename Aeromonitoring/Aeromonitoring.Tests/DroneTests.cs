using Aeromonitoring.Domain;

namespace Aeromonitoring.Tests;

public class DroneTests
{
    [Fact]
    public void SetChannel_UpdatesChannelAndSignal()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor);

        drone.SetChannel(ChannelState.Interference, 40);

        Assert.Equal(ChannelState.Interference, drone.Channel);
        Assert.Equal(40, drone.SignalLevel);
        Assert.True(drone.HasConnection);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void SetChannel_InvalidSignal_Throws(int signalLevel)
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => drone.SetChannel(ChannelState.Normal, signalLevel));
    }

    [Fact]
    public void SetChannel_Lost_DisablesConnection()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor);

        drone.SetChannel(ChannelState.Lost, 0);

        Assert.False(drone.HasConnection);
    }

    [Fact]
    public void SpendBattery_DoesNotGoBelowZero()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 5);

        drone.SpendBattery(10);

        Assert.Equal(0, drone.Battery);
    }

    [Fact]
    public void Charge_DoesNotExceedHundred()
    {
        var drone = new Drone("Дрон-1", DroneType.Multirotor, 90);

        drone.Charge(20);

        Assert.Equal(100, drone.Battery);
    }
}