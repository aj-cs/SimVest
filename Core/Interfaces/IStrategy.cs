using StockSimulator.Core;
namespace StockSimulator.Core.Interfaces;

public interface IStrategy
{
    IEnumerable<Trade> GenerateSignals(IReadOnlyList<Candle> history, Portfolio portfolio);
}
