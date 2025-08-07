using StockSimulator.Core;
using StockSimulator.Core.Interfaces;
using StockSimulator.Data;
using StockSimulator.Strategies;

namespace StockSimulator.App;

/// Encapsulates the paper trading replay logic ///

public class TradingController
{
    private readonly IPriceProvider _priceProvider;
    private readonly IStrategy _strategy;
    private readonly decimal _startingCash;

    public TradingController(IPriceProvider priceProvider, IStrategy strategy, decimal startingCash)
    {
        _priceProvider = priceProvider;
        _strategy = strategy;
        _startingCash = startingCash;
    }

    /// <summary>
    /// Runs the paper trading replay invoking callbacks for each bar and user action
    /// </summary>
    public async Task RunReplayAsync(string symbol, DateTime from, DateTime to,)
}
