using FluentAssertions;
using StockSimulator.Domain;

namespace StockSimulator.Tests;

public class MarginRiskTests
{
    [Fact]
    public void ShortProceedsIncrease_OnOpenShort_AndReturn_OnCover()
    {
        var settings = new MarginSettings { MarginEnabled = true, InitialMarginShort = 0.5m };
        var pf = new Portfolio { Cash = 1000m };

        // ppen short sell 2 @ $100 -> short proceeds +$200, margin requirement $100
        pf.ApplyExecution(OrderSide.Sell, "XYZ", 100m, 2, DateTimeOffset.UtcNow, Guid.NewGuid(), settings);
        pf.ShortProceeds.Should().Be(200m);

        // cover 1 @ $90 -> short proceeds return $90 to cash; remaining short proceeds should be $110
        pf.ApplyExecution(OrderSide.Buy, "XYZ", 90m, 1, DateTimeOffset.UtcNow, Guid.NewGuid(), settings);
        pf.ShortProceeds.Should().Be(110m);
        pf.Cash.Should().BeLessThan(1000m); // margin posted reduces free cash
    }

    [Fact]
    public void MarginCallAndForcedLiquidationThresholds_Work()
    {
        var settings = new MarginSettings
        {
            MarginEnabled = true,
            MaxPositionSizePercent = 1m,
            MaxShortExposurePercent = 1m,
            MarginCallThreshold = 0.30m,
            ForcedLiquidationThreshold = 0.20m
        };

        var pf = new Portfolio { Cash = 1000m };
        pf.GetOrAddPosition("ABC");

        // simulate a large borrowed cash and short proceeds to lower equity ratio
        pf.BorrowedCash = 900m;
        pf.ShortProceeds = 900m;

        var prices = new Dictionary<string, decimal> { { "ABC", 100m } };
        var equityRatio = pf.CalculateEquityRatio(prices, settings);
        equityRatio.Should().BeLessThanOrEqualTo(0.20m);
        pf.NeedsForcedLiquidation(prices, settings).Should().BeTrue();
        pf.IsMarginCall(prices, settings).Should().BeTrue();
    }
}



