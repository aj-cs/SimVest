namespace StockSimulator.Core.Interfaces;

public interface IQuoteProvider
{
    /// <summary>Latest trade price fora symbol (we cache to reduce calls).</summary>
    Task<decimal> GetLastPriceAsync(string symbol, CancellationToken ct = default);
}
