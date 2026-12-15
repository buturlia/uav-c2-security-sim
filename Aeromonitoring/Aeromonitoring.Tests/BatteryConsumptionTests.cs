using Aeromonitoring.Domain;

namespace Aeromonitoring.Tests;

public class BatteryConsumptionTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(10, 1)]
    [InlineData(10.1, 2)]
    [InlineData(15, 2)]
    [InlineData(100, 10)]
    [InlineData(111.8, 12)]
    public void Calculate_RoundsUp(double distance, int expected)
    {
        Assert.Equal(expected, BatteryConsumption.Calculate(distance));
    }

    [Fact]
    public void Calculate_NegativeDistance_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => BatteryConsumption.Calculate(-1));
    }
}