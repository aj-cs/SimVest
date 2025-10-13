namespace StockSimulator.Domain;

/// <summary>
/// Represents a snapshot of portfolio state at a specific point in time
/// </summary>
public sealed class PortfolioSnapshot
{
    public Guid PortfolioId { get; init; }
    public Guid Id { get; init; } = Guid.NewGuid();
    public decimal Cash { get; init; }
    public decimal BorrowedCash { get; init; }
    public decimal ShortProceeds { get; init; }
    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;
    public string Description { get; init; } = "";
}

