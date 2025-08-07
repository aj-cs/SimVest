namespace StockSimulator.Core.Interfaces;

public interface IPriceProvider
{
    Task<IEnumerable<Candle>> GetHistoryAsync(string symbol, DateTime from, DateTime to);
}
