using StockSimulator.Domain;
using StockSimulator.Core.Interfaces;

namespace StockSimulator.Core;

/// <summary>
/// Paper broker executing orders on intraday candles.
/// Liquidity is assumed infinite; partial fills not simulated in v1.
/// </summary>
public sealed class PaperBroker
{
    public Portfolio Portfolio { get; }

    // Quotes used only for instant market fills when settings prefer LastQuote.
    private readonly IQuoteProvider _quotes;
    private readonly BrokerSettings _settings;

    private readonly List<Order> _orders = new();
    private readonly HashSet<string> _symbols = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();

    public PaperBroker(IQuoteProvider quotes, BrokerSettings settings)
    {
        _quotes = quotes;
        _settings = settings;
        Portfolio = new Portfolio();
    }

    // ---- Public API (sync) ----

    public void SendOrder(Order order)
    {
        Validate(order);

        lock (_gate)
        {
            order.MarkOpen();
            _orders.Add(order);
            _symbols.Add(order.Symbol);
        }

        // Only do instant market fills if settings say so; otherwise, next-bar-open will handle it.
        if (order.Type == OrderType.Market && _settings.MarketFillMode == MarketFillMode.LastQuote)
        {
            var last = _quotes.GetLastPriceAsync(order.Symbol).GetAwaiter().GetResult();
            ExecuteFill(order, DateTimeOffset.UtcNow, last, order.Quantity);
            FinalizeIfClosed(order);
        }
    }

    public void CancelOrder(Guid orderId)
    {
        lock (_gate)
        {
            var o = _orders.FirstOrDefault(x => x.Id == orderId);
            if (o is null) return;
            o.MarkCancelled("user cancel");
            FinalizeIfClosed(o);
        }
    }

    public bool TryGetOrder(Guid id, out Order? order)
    {
        lock (_gate)
        {
            order = _orders.FirstOrDefault(x => x.Id == id);
            return order is not null;
        }
    }

    public IReadOnlyList<Order> GetOrdersSnapshot()
    {
        lock (_gate) return _orders.ToList();
    }

    public IReadOnlyCollection<string> GetSymbolsInUse()
    {
        lock (_gate) return _symbols.ToList().AsReadOnly();
    }

    /// <summary>Poller calls this for each new minute bar.</summary>
    public void OnNewBar(Candle bar)
    {
        List<Order> snapshot;
        lock (_gate)
        {
            snapshot = _orders
                .Where(o => o.Symbol.Equals(bar.Symbol, StringComparison.OrdinalIgnoreCase))
                .Where(o => o.IsActive)
                .ToList();
        }

        foreach (var o in snapshot)
        {
            // Market-at-next-open path if configured
            if (o.Type == OrderType.Market && _settings.MarketFillMode == MarketFillMode.NextBarOpen)
            {
                var remaining = o.RemainingQuantity;
                if (remaining > 0)
                {
                    ExecuteFill(o, bar.TimeUtc, bar.Open, remaining);
                    FinalizeIfClosed(o);
                }
                continue;
            }

            // Limit / Stop / StopLimit
            if (TryComputeFillPrice(o, bar, out var px))
            {
                var remaining = o.RemainingQuantity;
                if (remaining > 0)
                {
                    ExecuteFill(o, bar.TimeUtc, px, remaining);
                    FinalizeIfClosed(o);
                }
            }
        }

        // DAY cancellations around regular close (settings-controlled; default ~20:00 UTC)
        if (bar.IsRegular && bar.TimeUtc.TimeOfDay == _settings.RegularCloseUtc)
        {
            lock (_gate)
            {
                foreach (var o in _orders.Where(x =>
                        x.Symbol.Equals(bar.Symbol, StringComparison.OrdinalIgnoreCase) &&
                        x.TimeInForce == TimeInForce.Day &&
                        x.IsActive))
                {
                    o.MarkCancelled("day expiry");
                    FinalizeIfClosed(o);
                }
            }
        }
    }

    // ---- Internals ----

    private static void Validate(Order o)
    {
        if (string.IsNullOrWhiteSpace(o.Symbol)) throw new ArgumentException("Symbol is required.", nameof(o.Symbol));
        if (o.Quantity <= 0) throw new ArgumentException("Quantity must be > 0", nameof(o.Quantity));
        if (o.Type is OrderType.Limit or OrderType.StopLimit && o.LimitPrice is null)
            throw new ArgumentException("Limit/StopLimit requires LimitPrice", nameof(o.LimitPrice));
        if (o.Type is OrderType.Stop or OrderType.StopLimit && o.StopPrice is null)
            throw new ArgumentException("Stop/StopLimit requires StopPrice", nameof(o.StopPrice));
    }

    private static bool TryComputeFillPrice(Order o, Candle b, out decimal px)
    {
        px = 0m;
        switch (o.Type)
        {
            case OrderType.Limit:
                if (o.Side == OrderSide.Buy  && b.Low  <= o.LimitPrice!) { px = o.LimitPrice!.Value; return true; }
                if (o.Side == OrderSide.Sell && b.High >= o.LimitPrice!) { px = o.LimitPrice!.Value; return true; }
                return false;

            case OrderType.Stop:
                if (o.Side == OrderSide.Buy  && b.High >= o.StopPrice!) { px = b.Open; return true; }
                if (o.Side == OrderSide.Sell && b.Low  <= o.StopPrice!) { px = b.Open; return true; }
                return false;

            case OrderType.StopLimit:
                if (o.Side == OrderSide.Buy  && b.High >= o.StopPrice! && b.Low  <= o.LimitPrice!) { px = o.LimitPrice!.Value; return true; }
                if (o.Side == OrderSide.Sell && b.Low  <= o.StopPrice! && b.High >= o.LimitPrice!) { px = o.LimitPrice!.Value; return true; }
                return false;

            case OrderType.Market:
            default:
                return false; // market handled on submit or above
        }
    }

    private void ExecuteFill(Order o, DateTimeOffset t, decimal price, decimal qty)
    {
        lock (_gate)
        {
            // (Optional future: apply settings.SlippageBps to price here)

            Portfolio.ApplyExecution(o.Side, o.Symbol, price, qty, t, o.Id);

            // (Optional future: apply settings.Commission* to Portfolio.Cash here)

            o.ApplyFill(price, qty);
        }
    }

    private void FinalizeIfClosed(Order o)
    {
        if (!o.IsClosed) return;

        lock (_gate)
        {
            bool stillActiveForSymbol = _orders.Any(x =>
                !ReferenceEquals(x, o) &&
                x.Symbol.Equals(o.Symbol, StringComparison.OrdinalIgnoreCase) &&
                x.IsActive);

            if (!stillActiveForSymbol)
                _symbols.Remove(o.Symbol);
        }
    }
}
