using System.Collections.Concurrent;
using System.Collections.Generic;

namespace StockSimulator.Domain;

public sealed class Portfolio
{
    public decimal Cash { get; private set; } = 100_000m; // seed
    public IReadOnlyDictionary<string, Position> Positions => _positions;
    public List<Execution> TradeHistory { get; } = new();

    private readonly ConcurrentDictionary<string, Position> _positions = new();

    public Position GetOrAddPosition(string symbol) => _positions.GetOrAdd(symbol, s => new Position(s));

    public void Deposit(decimal amount) => Cash += amount;

    public void Withdraw(decimal amount)
    {
        if (amount > Cash)
        {
            throw new InvalidOperationException("Insufficient cash.");
        }
        Cash -= amount;
    }

    public Execution ApplyExecution(OrderSide side, string symbol, decimal price, decimal quantity, DateTimeOffset timeUtc, Guid orderId)
    {
        var cost = price * quantity;
        if (side == OrderSide.Buy)
        {
            if (cost > Cash)
            {
                throw new InvalidOperationException("Insufficient cash.");
            }

            Cash -= cost;
        }
        else
        {
            var pos = GetOrAddPosition(symbol);
            if (quantity > pos.Quantity)
            {
                throw new InvalidOperationException("Oversell (shorting disable).");
            }
            Cash += cost;
        }

        var p = GetOrAddPosition(symbol);
        p.ApplyExecution(side, price, quantity);

        var e = new Execution(orderId, symbol, timeUtc, price, quantity);
        TradeHistory.Add(e);

        return e;
    }

}
