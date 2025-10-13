namespace StockSimulator.Domain;

public sealed class Order
{
    public Guid PortfolioId { get; init; }
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Symbol { get; init; } = "";
    public OrderSide Side { get; init; }
    public OrderType Type { get; init; }
    public TimeInForce TimeInForce { get; init; } = TimeInForce.Day;
    public decimal Quantity { get; init; } // shares
    public decimal? LimitPrice { get; init; } // Limmit/StopLimit
    public decimal? StopPrice { get; init; } // Stop/StopLimit

    // mutable states
    public DateTimeOffset SubmittedAtUtc { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset LastUpdatedUtc { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.New;
    public decimal FilledQuantity { get; set; }
    public decimal? AvgFillPrice { get; set; }
    public string? CloseReason { get; set; }

    public decimal RemainingQuantity => Quantity - FilledQuantity;
    public bool IsActive => Status is OrderStatus.Open or OrderStatus.PartiallyFilled;
    public bool IsClosed => Status is OrderStatus.Filled or OrderStatus.Cancelled;

    public void MarkOpen()
    {
        if (Status != OrderStatus.New) return;
        Status = OrderStatus.Open;
        LastUpdatedUtc = DateTimeOffset.UtcNow;
    }

    public void MarkCancelled(string? reason = null)
    {
        if (IsClosed) return;
        Status = OrderStatus.Cancelled;
        CloseReason = reason;
        LastUpdatedUtc = DateTimeOffset.UtcNow;
    }

    public void ApplyFill(decimal price, decimal quantity)
    {
        if (quantity <= 0) return;

        var newFilled = FilledQuantity + quantity;

        AvgFillPrice = AvgFillPrice is null ? price
            : (((AvgFillPrice.Value * FilledQuantity) + (price * quantity)) / newFilled);

        FilledQuantity = newFilled;
        Status = FilledQuantity >= Quantity ? OrderStatus.Filled
                                            : OrderStatus.PartiallyFilled;
        LastUpdatedUtc = DateTimeOffset.UtcNow;
    }
}
