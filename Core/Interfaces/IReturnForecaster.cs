namespace StockSimulator.Core.Interfaces;

// Forecasts the next period return based on historical candles.
public interface IReturnForecaster
{
    decimal ForecastReturn(IReadOnlyList<Candle> history);
}
