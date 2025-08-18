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
        _broker.CancelOrder(orderId);
    }

    public Order GetOrder(Guid orderId)
    {
        throw new NotImplementedException();
    }
}


