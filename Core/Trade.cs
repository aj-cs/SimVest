namespace StockSimulator.Core;

public enum TradeType
{
    Buy,
    Sell
}

public record Trade(DateTime Time, string Symbol, TradeType Type, int Quantity, decimal Price);
