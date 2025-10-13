namespace StockSimulator.Domain;

public sealed class MarginSettings
{
    public bool MarginEnabled { get; set; } = true;
    public bool ShortSellingEnabled { get; set; } = true;

    // margin requirements
    public decimal InitialMarginLong { get; set; } = 0.50m; // 50% initial margin for long positions
    public decimal InitialMarginShort { get; set; } = 0.50m; // 50% initial margin for short positions
    public decimal MaintenanceMargin { get; set; } = 0.25m; // 25% maintenance margin

    // interest rates (annual) - mess around with this for till I get realistic rates
    public decimal MarginInterestRate { get; set; } = 0.12m; // 12% annual interest for borrowed cash
    public decimal ShortBorrowRate { get; set; } = 0.08m; // 8% annual interest for borrowed shares

    // account requirements
    public decimal MinimumAccountValue { get; set; } = 2000m; // Minimum equity to enable margin
    public decimal MinimumMaintenanceMargin { get; set; } = 1000m; // Minimum maintenance margin requirement

    // risk management settings
    public decimal MaxPositionSizePercent { get; set; } = 0.10m; // Max 10% of account value per position
    public decimal MaxShortExposurePercent { get; set; } = 0.25m; // Max 25% short exposure
    public decimal MarginCallThreshold { get; set; } = 0.30m; // Margin call at 30% equity ratio
    public decimal ForcedLiquidationThreshold { get; set; } = 0.20m; // Forced liquidation at 20% equity ratio
}
