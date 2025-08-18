namespace StockSimulator.Domain;

public sealed class Order
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Symbol { get; init; } = "";
    public OrderSide Side { get; init; }
    public OrderType Type { get; init; }
    public TimeInForce TimeInForce { get; init; } = TimeInForce.Day;
    public decimal Quantity { get; init; } // shares
    public decimal? LimitPrice { get; init; } // Limmit/StopLimit
    public decimal? StopPrice { get; init; } // Stop/StopLimit
    public DateTimeOffset SubmittedAtUtc { get; init; } = DateTimeOffset.UtcNow;

    public OrderStatus Status { get; internal set; } = OrderStatus.New;
    public decimal FilledQuantity { get; internal set; }
    public decimal? AvgFillPrice { get; internal set; }

    public List<Execution> Executions { get; } = new();
}
