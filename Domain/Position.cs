namespace StockSimulator.Domain;

public class Position
{
    public string Symbol { get; }
    public decimal Quantity { get; private set; } // >=0 (no shorting yet)
    public decimal AveragePrice { get; private set; } // volumne weighted price average of open quantty

    public Position(string symbol) => Symbol = symbol;

    public void ApplyExecution(OrderSide side, decimal execPrice, decimal execQuantity)
    {
        if (side == OrderSide.Buy)
        {
            var newQuantity = Quantity + execQuantity;
            AveragePrice = ((Quantity * AveragePrice) + (execQuantity * execPrice)) / (newQuantity == 0 ? 1 : newQuantity);
            Quantity = newQuantity;
        }
        else
        {
            if (execQuantity > Quantity)
            {
                throw new InvalidOperationException($"Cannot sell {execQuantity} > owned {Quantity} (shorting disabled)");
            }
            Quantity -= execQuantity;
            if (Quantity == 0)
            {
                AveragePrice = 0m;
            }
        }
    }
}
