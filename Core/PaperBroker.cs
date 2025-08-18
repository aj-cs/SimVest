using StockSimulator.Domain;
using StockSimulator.Core.Interfaces;

namespace StockSimulator.Core;

/// <summary>
/// Paper broker executing orders on intraday candles.
/// Liquidity is assumed infinite; partial fills not simulated in v1.
/// </summary>

public sealed class PaperBroker
{
    public Portfolio Portfolio { get; } = new();
    private readonly IPriceProvider _priceProvider;
    private readonly BrokerSettings _settings = new();
    private readonly List<Order> _orders = new();

    public PaperBroker(IPriceProvider priceProvider)
    {
        _priceProvider = priceProvider;
    }
    public void SendOrder(Order order) => _orders.Add(order);
    public void CancelOrder(Guid orderId)
    {
        var o = _orders.FirstOrDefault(o => o.Id == orderId);
        if (o is not null)
        {
            o.Status = OrderStatus.Cancelled;
        }
    }

}
