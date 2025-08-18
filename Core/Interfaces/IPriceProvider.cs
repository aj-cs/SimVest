using StockSimulator.Domain;

namespace StockSimulator.Core.Interfaces;

/// <summary>
/// Provides historical price data for a given symbol.
/// </summary>
public interface IPriceProvider
{
    /// <summary>Intraday candles, ascending by time, UTC timestamps.</summary>
    Task<IReadOnlyList<Candle>> GetIntradayAsync(
        string symbol,
        string interval,                // "1Min","5Min","15Min","30Min","60Min"
        bool extendedHours = false,
        CancellationToken ct = default);
}
