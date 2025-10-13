using FluentAssertions;
using Moq;
using StockSimulator.Core;
using StockSimulator.Core.Interfaces;
using StockSimulator.Database.Repositories;
using StockSimulator.Domain;

namespace StockSimulator.Tests;

public class ForcedLiquidationTests
{
    [Fact]
    public void PerformForcedLiquidation_ClosesPositions_WhenThresholdBreached()
    {
        // arrange broker with high thresholds to trigger liquidation
        var settings = new BrokerSettings
        {
            MarginSettings = new MarginSettings
            {
                MarginEnabled = true,
                ForcedLiquidationThreshold = 1.10m, // ensure trigger even if equity ratio ~1
                MaxPositionSizePercent = 1m,
                MaxShortExposurePercent = 1m,
            }
        };

        var repo = new Mock<ITradingRepository>(MockBehavior.Strict);
        repo.Setup(x => x.GetFirstPortfolioAsync()).ReturnsAsync(new PortfolioAccount { UserId = Guid.NewGuid(), Name = "Default" });
        repo.Setup(x => x.GetLatestPortfolioSnapshotAsync(It.IsAny<Guid>())).ReturnsAsync((PortfolioSnapshot?)null);
        repo.Setup(x => x.GetAllOrdersAsync(It.IsAny<Guid?>())).ReturnsAsync(Array.Empty<Order>());
        repo.Setup(x => x.GetPositionAsync(It.IsAny<Guid>(), It.IsAny<string>())).ReturnsAsync((Position?)null);
        repo.Setup(x => x.SavePositionAsync(It.IsAny<Position>())).Returns(Task.CompletedTask);
        repo.Setup(x => x.UpdatePositionAsync(It.IsAny<Position>())).Returns(Task.CompletedTask);
        repo.Setup(x => x.SaveChangesAsync()).ReturnsAsync(1);

        var quotes = new Mock<IQuoteProvider>(MockBehavior.Strict);
        quotes.Setup(q => q.GetLastPriceAsync("ABC", It.IsAny<CancellationToken>())).ReturnsAsync(100m);

        var broker = new PaperBroker(quotes.Object, settings, () => repo.Object);
        var pid = broker.GetPortfolioIds().First();
        var pf = broker.GetPortfolio(pid);

        // seed a long position and simulate debt to cross thres
        pf.ApplyExecution(OrderSide.Buy, "ABC", 200m, 10, DateTimeOffset.UtcNow, Guid.NewGuid(), settings.MarginSettings);
        pf.BorrowedCash = 80_000m; // simulate high debt (not strictly necessary with threshold 1.10)

        broker.CheckRiskManagement();

        // assert position liquidated (closed)
        pf.Positions.TryGetValue("ABC", out var pos).Should().BeTrue();
        pos!.Quantity.Should().Be(0);
    }
}


