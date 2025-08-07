namespace StockSimulator.Core;

public class Position
{
    public string Symbol { get; init; } = string.Empty;
    public int Quantity { get; private set; }
    public decimal AveragePrice { get; private set; }

    public void ApplyTrade(Trade t)
    {
        if (t.Type == TradeType.Buy)
        {
            AveragePrice = ((AveragePrice * Quantity)
                    + (t.Price * t.Quantity)) / (Quantity + t.Quantity);
        }
        else
        {
            Quantity -= t.Quantity;
        }
    }
}

