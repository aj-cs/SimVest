using System;
using System.Collections.Generic;
using StockSimulator.Core;
using StockSimulator.Core.Interfaces;

namespace StockSimulator.Models;
/// <param name="alpha">Smoothing factor between 0 and 1 (higher = more weight on recent returns)</param>

public class EmaReturnForecaster : IReturnForecaster
{
    private readonly double _alpha;
    public EmaReturnForecaster(double alpha = 0.2)
    {
        if (alpha <= 0 || alpha >= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(alpha));
        }
        _alpha = alpha;
    }

    public decimal ForecastReturn(IReadOnlyList<Candle> history)
    {
        if (history.Count < 2)
        {
            return 0m;
        }

        var returns = history
            .Zip(history.Skip(1), (prev, curr) => (curr.Close - prev.Close) / prev.Close)
            .Select(r => (double)r)
            .ToList();

        double ema = returns[0];
        for (int i = 1; i < returns.Count; i++)
        {
            ema = _alpha * returns[i] + (1 - _alpha) * ema;
        }
        return (decimal)ema;
    }
}
