namespace StockSimulator.Core;

public class Portfolio
{
    public decimal Cash { get; private set; }
    public Dictionary<string, Position> Positions { get; } = new();
    public List<Trade> TradeHistory { get; } = new();

    public Portfolio(decimal startingCash)
    {
        Cash = startingCash;
    }

    public bool TryExecute(Trade t)
    {
        decimal cost = t.Price * t.Quantity;
        if (t.Type == TradeType.Buy && cost > Cash)
        {
            return false;
        }

        Cash += t.Type == TradeType.Buy ? -cost : cost;
        if (!Positions.ContainsKey(t.Symbol))
        {
            Positions[t.Symbol] = new Position { Symbol = t.Symbol };
        }
        Positions[t.Symbol].ApplyTrade(t);
        return true;
    }
}
