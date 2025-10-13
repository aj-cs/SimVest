namespace StockSimulator.Domain;

public sealed class Execution
{
    public Guid PortfolioId { get; init; }
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid OrderId { get; init; }
    public string Symbol { get; init; } = "";
    public DateTimeOffset TimeUtc { get; init; }
    public decimal Price { get; init; }
    public decimal Quantity { get; init; }

    public Execution(Guid orderId, string symbol, DateTimeOffset timeUtc, decimal price, decimal quantity) => (OrderId, Symbol, TimeUtc, Price, Quantity) = (orderId, symbol, timeUtc, price, quantity);
}
