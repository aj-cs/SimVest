namespace StockSimulator.Domain;

public sealed class PortfolioAccount
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Name { get; set; } = "Default";
    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;
}


