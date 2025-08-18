using StockSimulator.Domain;

namespace StockSimulator.Web.Dtos;

public static class OrderDtos
{
    public sealed class NewOrderRequest
    {
        public string Symbol { get; set; } = "";
        public OrderSide Side { get; set; }
        public OrderType Type { get; set; }
        public TimeInForce TimeInForce { get; set; }
        public decimal Quantity { get; set; }
        public decimal? LimitPrice { get; set; }
        public decimal? StopPrice { get; set; }
    }
}

