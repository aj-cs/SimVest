using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using StockSimulator.Core;
using StockSimulator.Core.Interfaces;
using StockSimulator.Database;
using StockSimulator.Database.Repositories;
using StockSimulator.Domain;

namespace StockSimulator.Tests;

public class StartupConsistencyTests
{
    [Fact]
    public void RebuildsPositionsFromFilledOrdersAndRecomputesShortProceeds()
    {
        // create a DB with filled orders that make up a net short position
        var options = new DbContextOptionsBuilder<TradingDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new TradingDbContext(options);
        var repo = new TradingRepository(db);

        var user = new UserAccount { Email = "u@test" };
        db.Users.Add(user);
        var pf = new PortfolioAccount { UserId = user.Id, Name = "P" };
        db.Portfolios.Add(pf);
        db.SaveChanges();

        // sell 10 AAPL @ 100, Buy 4 AAPL @ 90 => net short 6 @ avg from buys for long part only
        var sell = new Order { PortfolioId = pf.Id, Symbol = "AAPL", Side = OrderSide.Sell, Type = OrderType.Market, Quantity = 10, FilledQuantity = 10, AvgFillPrice = 100m, Status = OrderStatus.Filled };
        var buy = new Order { PortfolioId = pf.Id, Symbol = "AAPL", Side = OrderSide.Buy, Type = OrderType.Market, Quantity = 4, FilledQuantity = 4, AvgFillPrice = 90m, Status = OrderStatus.Filled };
        db.Orders.AddRange(sell, buy);
        // seed a snapshot for cash values
        db.PortfolioSnapshots.Add(new PortfolioSnapshot { PortfolioId = pf.Id, Cash = 100_000m, BorrowedCash = 0m, ShortProceeds = 0m });
        db.SaveChanges();

        var quotes = new Mock<IQuoteProvider>(MockBehavior.Strict);
        quotes.Setup(q => q.GetLastPriceAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
              .Returns((string s, CancellationToken _) => Task.FromResult(95m));

        Func<ITradingRepository> rf = () => repo;

        // create broker which triggers LoadPortfolioFromDatabase
        var broker = new PaperBroker(quotes.Object, new BrokerSettings(), rf);
        var p = broker.GetPortfolio(pf.Id);

        // net short 6 and recomputed short proceeds = 6 * average price of short legs (from orders logic: adds short legs at their own price)
        p.Positions.Should().ContainKey("AAPL");
        var pos = p.Positions["AAPL"];
        pos.Quantity.Should().Be(-6);
        // ShortProceeds recomputed as sum(|qty| * avgPrice) for shorts in portfolio loader
        p.ShortProceeds.Should().BeApproximately(Math.Abs(pos.Quantity) * pos.AveragePrice, 0.0001m);
    }
}


