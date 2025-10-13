using FluentAssertions;
using StockSimulator.Domain;

namespace StockSimulator.Tests;

public class OrderLifecycleTests
{
    [Fact]
    public void ApplyFillTransitionsOpenPartialFilled()
    {
        var o = new Order { Symbol = "AAPL", Side = OrderSide.Buy, Type = OrderType.Limit, TimeInForce = TimeInForce.Day, Quantity = 2, LimitPrice = 250m };
        o.MarkOpen();
        o.Status.Should().Be(OrderStatus.Open);
        o.ApplyFill(250m, 1);
        o.Status.Should().Be(OrderStatus.PartiallyFilled);
        o.ApplyFill(250m, 1);
        o.Status.Should().Be(OrderStatus.Filled);
        o.FilledQuantity.Should().Be(2);
    }
}


