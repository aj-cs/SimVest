namespace StockSimulator.Core;

using System.Collections.Generic;
using System.Linq;
using StockSimulator.Core.Interfaces;

public class Backtester
{
    private readonly IPriceProvider _prices;
    private readonly IStrategy _strategy;

    public Backtester(IPriceProvider prices, IStrategy strategy)
    {
        _prices = prices;
        _strategy = strategy;
    }

    public async Task<Portfolio> Run(string symbol, DateTime from, DateTime to, decimal startingCash)
    {
        var portfolio = new Portfolio(startingCash);
        var history = (await _prices.GetHistoryAsync(symbol, from, to)).ToList();

        foreach (var candle in history)
        {
            var slice = history.Where(c => c.Time <= candle.Time).ToList();
            var signals = _strategy.GenerateSignals(slice, portfolio);
            foreach (var trade in signals)
            {
                portfolio.TryExecute(trade);
            }
        }
        return portfolio;
    }
}
