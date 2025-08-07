using System.Linq;
using StockSimulator.Core;
using StockSimulator.Core.Interfaces;

namespace StockSimulator.Strategies;
public class SmaCrossStrategy : IStrategy
{
    private readonly int _fast, _slow;
    public SmaCrossStrategy(int fast = 20, int slow = 50)
    {
        _fast = fast;
        _slow = slow;
    }

    public IEnumerable<Trade> GenerateSignals(IReadOnlyList<Candle> history, Portfolio portfolio)
    {
        if (history.Count < _slow)
        {
            yield break;
        }

        var last = history.Last();
        decimal fastSma = history.Skip(history.Count - _fast).Average(x => x.Close);
        decimal slowSma = history.Skip(history.Count - _slow).Average(x => x.Close);
        bool hasPos = portfolio.Positions.TryGetValue(last.Symbol, out var p) && p.Quantity > 0;

        if (fastSma > slowSma && !hasPos)
        {
            yield return new Trade(last.Time, last.Symbol, TradeType.Buy, 10, last.Close);
            // 10 is just for test
            // replace with something like
            // int qty = (int)(portfolio.Cash * 0.05m / last.Close);  // invest 5% of cash
        }
        else if (fastSma < slowSma && hasPos)
        {
            yield return new Trade(last.Time, last.Symbol, TradeType.Sell, p.Quantity, last.Close);
        }
    }
}
