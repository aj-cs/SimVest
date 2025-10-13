using FluentAssertions;
using StockSimulator.Domain;

namespace StockSimulator.Tests;

public class PositionAveragePriceTests
{
    [Fact]
    public void AveragePriceIncreasesOnAdds()
    {
        var p = new Position("AAPL");
        p.ApplyExecution(OrderSide.Buy, 200m, 1);
        p.ApplyExecution(OrderSide.Buy, 250m, 1);
        p.Quantity.Should().Be(2);
        p.AveragePrice.Should().Be(225m);
    }
}



