using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using StockSimulator.Core;
using StockSimulator.Core.Interfaces;
using StockSimulator.Database;
using StockSimulator.Database.Repositories;
using StockSimulator.Domain;

namespace StockSimulator.Tests;

public class MultiPortfolioIsolationTests
{
    private static (PaperBroker broker, TradingDbContext db, TradingRepository repo, Guid p1, Guid p2) CreateSystem()
    {
        var options = new DbContextOptionsBuilder<TradingDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new TradingDbContext(options);
        var repo = new TradingRepository(db);

        var quotes = new Mock<IQuoteProvider>(MockBehavior.Strict);
        quotes.Setup(q => q.GetLastPriceAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
              .Returns((string s, CancellationToken _) => Task.FromResult(s.Equals("AAPL", StringComparison.OrdinalIgnoreCase) ? 190m : 50m));

        // factory to create repos for broker calls
        Func<ITradingRepository> repoFactory = () => repo;

        var broker = new PaperBroker(quotes.Object, new BrokerSettings
        {
            MarketFillMode = MarketFillMode.LastQuote,
            MarginSettings = new MarginSettings { MarginEnabled = true }
        }, repoFactory);

        // seed two users and portfolios
        var u1 = new UserAccount { Email = "u1@test" };
        var u2 = new UserAccount { Email = "u2@test" };
        db.Users.Add(u1);
        db.Users.Add(u2);
        var p1 = new PortfolioAccount { UserId = u1.Id, Name = "P1" };
        var p2 = new PortfolioAccount { UserId = u2.Id, Name = "P2" };
        db.Portfolios.AddRange(p1, p2);
        db.SaveChanges();

        // ensure broker knows about them when accessed
        _ = broker.GetPortfolio(p1.Id);
        _ = broker.GetPortfolio(p2.Id);

        return (broker, db, repo, p1.Id, p2.Id);
    }

    [Fact]
    public void OrdersStayIsolatedBetweenPortfolios()
    {
        var (broker, db, repo, p1, p2) = CreateSystem();

        var o1 = new Order { PortfolioId = p1, Symbol = "AAPL", Side = OrderSide.Buy, Type = OrderType.Limit, Quantity = 10, LimitPrice = 190m };
        var o2 = new Order { PortfolioId = p2, Symbol = "PLTR", Side = OrderSide.Sell, Type = OrderType.Limit, Quantity = 5, LimitPrice = 50m };

        broker.SendOrder(o1);
        broker.SendOrder(o2);

        var p1Orders = broker.GetOrdersSnapshot(p1);
        var p2Orders = broker.GetOrdersSnapshot(p2);

        p1Orders.Should().ContainSingle(x => x.Id == o1.Id);
        p2Orders.Should().ContainSingle(x => x.Id == o2.Id);

        p1Orders.Should().OnlyContain(x => x.PortfolioId == p1);
        p2Orders.Should().OnlyContain(x => x.PortfolioId == p2);
    }

    [Fact]
    public void PositionsAndExecutionsAreScopedByPortfolio()
    {
        var (broker, db, repo, p1, p2) = CreateSystem();

        // price assumptions: AAPL 190, PLTR 50 (from quotes mock)
        // use limit orders and simulate bars to avoid market-hours dependency
        var buyA1 = new Order { PortfolioId = p1, Symbol = "AAPL", Side = OrderSide.Buy, Type = OrderType.Limit, Quantity = 2, LimitPrice = 190m };
        var sellP2 = new Order { PortfolioId = p2, Symbol = "PLTR", Side = OrderSide.Sell, Type = OrderType.Limit, Quantity = 3, LimitPrice = 50m };

        broker.SendOrder(buyA1);
        broker.SendOrder(sellP2);

        // simulate bar updates that cross the limits
        var t = DateTimeOffset.UtcNow;
        broker.OnNewBar(new Candle(t, 190m, 191m, 189m, 190m, 1000, "AAPL", "1Min", true));
        broker.OnNewBar(new Candle(t, 50m, 51m, 49m, 50m, 1000, "PLTR", "1Min", true));

        // persist via repository like controller would do
        var p1Orders = broker.GetOrdersSnapshot(p1);
        var p2Orders = broker.GetOrdersSnapshot(p2);
        foreach (var o in p1Orders.Concat(p2Orders))
            db.Orders.Add(o);
        db.SaveChanges();

        // save positions
        // broker already updated in-memory; simulate the DB upsert path by asking for portfolio snapshot save
        db.PortfolioSnapshots.Add(new PortfolioSnapshot { PortfolioId = p1, Cash = broker.GetPortfolio(p1).Cash, ShortProceeds = broker.GetPortfolio(p1).ShortProceeds, BorrowedCash = broker.GetPortfolio(p1).BorrowedCash });
        db.PortfolioSnapshots.Add(new PortfolioSnapshot { PortfolioId = p2, Cash = broker.GetPortfolio(p2).Cash, ShortProceeds = broker.GetPortfolio(p2).ShortProceeds, BorrowedCash = broker.GetPortfolio(p2).BorrowedCash });
        db.SaveChanges();

        // verify isolation
        var p1Positions = repo.GetAllPositionsAsync(p1).GetAwaiter().GetResult();
        var p2Positions = repo.GetAllPositionsAsync(p2).GetAwaiter().GetResult();

        p1Positions.Should().OnlyContain(x => x.PortfolioId == p1);
        p2Positions.Should().OnlyContain(x => x.PortfolioId == p2);

        // no cross-contamination of symbols
        p1Positions.Select(x => x.Symbol).Should().NotContain("PLTR");
        p2Positions.Select(x => x.Symbol).Should().NotContain("AAPL");
    }
}


