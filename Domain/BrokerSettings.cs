namespace StockSimulator.Domain;

public sealed class BrokerSettings
{
    public MarketFillMode MarketFillMode { get; set; } = MarketFillMode.LastQuote;
    public TimeSpan RegularCloseUtc { get; init; } = new(20, 0, 0);
    public bool IncludeExtendedHours { get; set; } = false; // pre/post disabled by default
    public bool AllowExtendedHours { get; init; } = false;
    public string Interval { get; set; } = "1Min"; // primary interval for fills
    public MarginSettings MarginSettings { get; set; } = new();
}
