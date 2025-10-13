using StockSimulator.Domain;
using StockSimulator.Core;
using StockSimulator.Core.Interfaces;

namespace StockSimulator.App;

public class TradingController
{
    private readonly PaperBroker _broker;

    public TradingController(PaperBroker broker)
    {
        _broker = broker;
    }

    public void SendOrder(Order order)
    {
        _broker.SendOrder(order);
    }

    public void CancelOrder(Guid orderId)
    {
        if (_broker.TryGetOrder(orderId, out var o) && o is not null)
        {
            _broker.CancelOrder(orderId, o.PortfolioId);
        }
    }

    public Order GetOrder(Guid orderId)
    {
        throw new NotImplementedException();
    }
}


