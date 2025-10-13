using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using StockSimulator.Core;
using StockSimulator.Core.Interfaces;
using StockSimulator.Database;
using StockSimulator.Database.Repositories;
using StockSimulator.Domain;
using StockSimulator.Web.Services;

namespace StockSimulator.Tests;

public class MarketDataPollerBehaviorTests
{
    private sealed class TestPriceProvider : IPriceProvider
    {
        private readonly Dictionary<string, List<Candle>> _barsBySymbol = new(StringComparer.OrdinalIgnoreCase);
        public void Seed(string symbol, params Candle[] bars)
        {
            if (!_barsBySymbol.TryGetValue(symbol, out var list))
            {
                list = new List<Candle>();
                _barsBySymbol[symbol] = list;
            }
            list.AddRange(bars);
        }

        public Task<IReadOnlyList<Candle>> GetIntradayAsync(string symbol, string interval, bool includeExtendedHours, CancellationToken ct)
        {
            _barsBySymbol.TryGetValue(symbol, out var list);
            IReadOnlyList<Candle> result = (list ?? new List<Candle>()).ToList();
            return Task.FromResult(result);
        }
    }

    private static (MarketDataPoller poller, PaperBroker broker, TestPriceProvider prices, TradingDbContext db, Guid p1, Guid p2) CreateSystem()
    {
        var options = new DbContextOptionsBuilder<TradingDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new TradingDbContext(options);
        var repo = new TradingRepository(db);

        var quotes = new Mock<IQuoteProvider>(MockBehavior.Strict);
        quotes.Setup(q => q.GetLastPriceAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
              .Returns((string s, CancellationToken _) => Task.FromResult(s.Equals("AAPL", StringComparison.OrdinalIgnoreCase) ? 190m : 50m));

        Func<ITradingRepository> repoFactory = () => repo;
        var broker = new PaperBroker(quotes.Object, new BrokerSettings
        {
            MarketFillMode = MarketFillMode.NextBarOpen, // let OnNewBar fill
            MarginSettings = new MarginSettings { MarginEnabled = true }
        }, repoFactory);

        // seed accounts
        var u1 = new UserAccount { Email = "u1@test" };
        var u2 = new UserAccount { Email = "u2@test" };
        db.Users.AddRange(u1, u2);
        var p1 = new PortfolioAccount { UserId = u1.Id, Name = "P1" };
        var p2 = new PortfolioAccount { UserId = u2.Id, Name = "P2" };
        db.Portfolios.AddRange(p1, p2);
        db.SaveChanges();

        // ensure broker knows them
        _ = broker.GetPortfolio(p1.Id);
        _ = broker.GetPortfolio(p2.Id);

        var prices = new TestPriceProvider();
        var logger = Mock.Of<ILogger<MarketDataPoller>>();
        var poller = new MarketDataPoller(logger, prices, broker);

        return (poller, broker, prices, db, p1.Id, p2.Id);
    }

    [Fact]
    public void SymbolsUnionFromAllPortfoliosIsPolled()
    {
        var (_, broker, prices, db, p1, p2) = CreateSystem();

        // place orders in two portfolios for different symbols
        broker.SendOrder(new Order { PortfolioId = p1, Symbol = "AAPL", Side = OrderSide.Buy, Type = OrderType.Limit, Quantity = 1, LimitPrice = 190m });
        broker.SendOrder(new Order { PortfolioId = p2, Symbol = "PLTR", Side = OrderSide.Buy, Type = OrderType.Limit, Quantity = 1, LimitPrice = 50m });

        var syms = broker.GetSymbolsInUse();
        syms.Should().Contain(new[] { "AAPL", "PLTR" });
    }

    [Fact]
    public void InterestAndShortBorrowFeesAreChargedDaily()
    {
        var (poller, broker, prices, db, p1, _) = CreateSystem();

        // create a margin long and a short to accrue both types
        // use limit orders to avoid market-hours guard, then simulate bars
        broker.SendOrder(new Order { PortfolioId = p1, Symbol = "AAPL", Side = OrderSide.Buy, Type = OrderType.Limit, Quantity = 50, LimitPrice = 190m });
        broker.SendOrder(new Order { PortfolioId = p1, Symbol = "PLTR", Side = OrderSide.Sell, Type = OrderType.Limit, Quantity = 50, LimitPrice = 50m });

        // seed some bars so PollSymbol would run when CheckAndChargeInterest collects prices
        var t0 = DateTimeOffset.UtcNow;
        prices.Seed("AAPL", new Candle(t0.AddMinutes(1), 190, 191, 189, 190, 1, "AAPL", "1Min", true));
        prices.Seed("PLTR", new Candle(t0.AddMinutes(1), 50, 51, 49, 50, 1, "PLTR", "1Min", true));

        // fire bars to trigger fills
        var now = DateTimeOffset.UtcNow;
        broker.OnNewBar(new Candle(now, 190m, 191m, 189m, 190m, 1, "AAPL", "1Min", true));
        broker.OnNewBar(new Candle(now, 50m, 51m, 49m, 50m, 1, "PLTR", "1Min", true));

        // manually invoke the polling helper behavior by calling portfolio methods directly
        // we simulate by directly calling portfolio methods as poller would do
        var currentPrices = new Dictionary<string, decimal> { { "AAPL", 190m }, { "PLTR", 50m } };
        var pf = broker.GetPortfolio(p1);

        // move position calc clocks back one day to force accrual
        foreach (var pos in pf.Positions.Values)
        {
            pos.LastInterestCalculation = pos.LastInterestCalculation.AddDays(-1.2);
            pos.LastShortBorrowCalculation = pos.LastShortBorrowCalculation.AddDays(-1.2);
        }

        pf.UpdateAllInterest(new MarginSettings(), currentPrices);
        var cashBefore = pf.Cash;
        pf.ChargeAccruedInterest();
        var cashAfter = pf.Cash;

        cashAfter.Should().BeLessThan(cashBefore); // fees reduced cash
    }
}


