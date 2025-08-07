using System;
using System.Collections.Generic;
using System.Linq;
using StockSimulator.Core;
using StockSimulator.Core.Interfaces;
using YahooFinanceApi;
namespace StockSimulator.Data;

public class YahooPriceProvider : IPriceProvider
{
    public async Task<IEnumerable<StockSimulator.Core.Candle>> GetHistoryAsync(string symbol, DateTime from, DateTime to)
    {
        var history = await Yahoo.GetHistoricalAsync(symbol, from, to, Period.Daily);
        return history.Select(h => new StockSimulator.Core.Candle(h.DateTime, h.Open, h.High, h.Low, h.Close, symbol));
    }
}
