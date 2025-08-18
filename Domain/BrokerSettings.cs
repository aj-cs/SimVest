namespace StockSimulator.Domain;

public sealed class BrokerSettings
{
    public MarketFillMode MarketFillMode { get; set; } = MarketFillMode.LastQuote;
    public bool IncludeExtendedHours { get; set; } = false; // pre/post disabled by default
    public string Interval { get; set; } = "1Min"; // primary interval for fills
}
