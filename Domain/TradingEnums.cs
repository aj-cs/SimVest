namespace StockSimulator.Domain;

public enum OrderSide { Buy, Sell }
public enum OrderType { Market, Limit, Stop, StopLimit }
public enum TimeInForce { Day, Gtc }
public enum OrderStatus { New, Open, PartiallyFilled, Filled, Cancelled, Rejected }

public enum MarketFillMode
{
    NextBarOpen, // fill on next 1 min bar open (so that twe dont have an extra API hit)
    LastQuote // fill immediately using latest trade price (REST call)
}
