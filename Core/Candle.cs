namespace StockSimulator.Core;

public record Candle(DateTime Time, decimal Open, decimal Close, decimal High, decimal Low, string Symbol);

