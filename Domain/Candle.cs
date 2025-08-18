namespace StockSimulator.Domain;

public readonly record struct Candle(
        DateTimeOffset TimeUtc,
        decimal Open,
        decimal High,
        decimal Low,
        decimal Close,
        long Volume,
        string Symbol,
        string Interval, //"1Min", "5Min", ...
        bool IsRegular // true = 09:30-16:00 ET
        );
