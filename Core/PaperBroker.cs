using StockSimulator.Domain;
using StockSimulator.Core.Interfaces;
using StockSimulator.Database.Repositories;

namespace StockSimulator.Core;

/// <summary>
/// Paper broker executing orders on intraday candles.
/// Liquidity is assumed infinite; partial fills not simulated in v1.
/// </summary>
public sealed class PaperBroker
{
    // Default portfolio accessor for backward compatibility (first/primary portfolio)
    public Portfolio Portfolio => _portfolios.TryGetValue(_defaultPortfolioId, out var p) ? p : new Portfolio();

    // Quotes used only for instant market fills when settings prefer LastQuote.
    private readonly IQuoteProvider _quotes;
    private readonly BrokerSettings _settings;
    private readonly Func<ITradingRepository> _repositoryFactory;

    private readonly Dictionary<Guid, Portfolio> _portfolios = new();
    private readonly Dictionary<Guid, List<Order>> _ordersByPortfolio = new();
    private readonly HashSet<string> _symbols = new(StringComparer.OrdinalIgnoreCase); // union of all
    private readonly object _gate = new();
    private Guid _defaultPortfolioId;

    public PaperBroker(IQuoteProvider quotes, BrokerSettings settings, Func<ITradingRepository> repositoryFactory)
    {
        _quotes = quotes;
        _settings = settings;
        _repositoryFactory = repositoryFactory;

        // Ensure a default portfolio exists and load it
        var repo = _repositoryFactory();
        var first = repo.GetFirstPortfolioAsync().GetAwaiter().GetResult();
        if (first is null)
        {
            var user = new UserAccount { Email = "default@local" };
            repo.SaveUserAsync(user).GetAwaiter().GetResult();
            var portfolio = new PortfolioAccount { UserId = user.Id, Name = "Default" };
            repo.SavePortfolioAsync(portfolio).GetAwaiter().GetResult();
            repo.SaveChangesAsync().GetAwaiter().GetResult();
            _defaultPortfolioId = portfolio.Id;
        }
        else
        {
            _defaultPortfolioId = first.Id;
        }

        var p = LoadPortfolioFromDatabase(_defaultPortfolioId);
        lock (_gate)
        {
            _portfolios[_defaultPortfolioId] = p;
            _ordersByPortfolio[_defaultPortfolioId] = new List<Order>();
        }
        LoadPendingOrdersFromDatabase(_defaultPortfolioId);
    }

    private Portfolio LoadPortfolioFromDatabase(Guid portfolioId)
    {
        try
        {
            var repository = _repositoryFactory();
            
            // Load latest portfolio snapshot for cash amount
            var latestSnapshot = repository.GetLatestPortfolioSnapshotAsync(portfolioId).GetAwaiter().GetResult();
            var cash = latestSnapshot?.Cash ?? 100_000m; // Default to $100k if no snapshot
            var borrowedCash = latestSnapshot?.BorrowedCash ?? 0m;
            var shortProceeds = latestSnapshot?.ShortProceeds ?? 0m;

            // Create portfolio with loaded data
            var portfolio = new Portfolio();
            
            // Set cash (need to withdraw the difference from default)
            if (cash != 100_000m)
            {
                var difference = cash - 100_000m;
                if (difference > 0)
                    portfolio.Deposit(difference);
                else
                    portfolio.Withdraw(-difference);
            }
            
            // Set margin-related fields
            portfolio.BorrowedCash = borrowedCash;
            portfolio.ShortProceeds = shortProceeds;

            // Rebuild positions from orders to ensure consistency
            var allOrders = repository.GetAllOrdersAsync(portfolioId).GetAwaiter().GetResult();
            var filledOrders = allOrders.Where(o => o.Status == OrderStatus.Filled).ToList();
            
            Console.WriteLine($"[INIT] Rebuilding positions from {filledOrders.Count} filled orders");
            
            // Group orders by symbol and rebuild positions
            var ordersBySymbol = filledOrders.GroupBy(o => o.Symbol);
            
            foreach (var symbolGroup in ordersBySymbol)
            {
                var symbol = symbolGroup.Key;
                var orders = symbolGroup.ToList();
                
                // Calculate net quantity and average price
                decimal netQuantity = 0;
                decimal totalCost = 0;
                decimal totalQuantity = 0;
                
                foreach (var order in orders)
                {
                    var quantity = order.Side == OrderSide.Buy ? order.FilledQuantity : -order.FilledQuantity;
                    netQuantity += quantity;
                    
                    if (order.Side == OrderSide.Buy)
                    {
                        totalCost += order.FilledQuantity * (order.AvgFillPrice ?? 0);
                        totalQuantity += order.FilledQuantity;
                    }
                }
                
                if (netQuantity != 0)
                {
                    var averagePrice = totalQuantity > 0 ? totalCost / totalQuantity : 0;
                    
                    var position = new Position(symbol, netQuantity, averagePrice);
                    
                    // We need to use reflection to access the private _positions field
                    var positionsField = typeof(Portfolio).GetField("_positions", 
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    var positionsDict = positionsField?.GetValue(portfolio) as System.Collections.Concurrent.ConcurrentDictionary<string, Position>;
                    positionsDict?.TryAdd(symbol, position);
                    
                    Console.WriteLine($"[INIT] Rebuilt position {symbol}: {netQuantity} @ {averagePrice:C}");
                }
            }

            // Seed poller symbols with all current position symbols
            lock (_gate)
            {
                foreach (var pos in portfolio.Positions.Values)
                {
                    _symbols.Add(pos.Symbol);
                }
            }

            // Recompute short proceeds from current short positions to avoid desync
            var recomputedShortProceeds = 0m;
            foreach (var pos in portfolio.Positions.Values)
            {
                if (pos.IsShort && pos.AbsoluteQuantity > 0)
                {
                    recomputedShortProceeds += pos.AbsoluteQuantity * pos.AveragePrice;
                }
            }
            portfolio.ShortProceeds = recomputedShortProceeds;

            Console.WriteLine($"[INIT] Loaded portfolio {portfolioId} from database - Cash: {cash:C}, Positions: {ordersBySymbol.Count()} | ShortProceeds: {portfolio.ShortProceeds:C}");
            return portfolio;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[INIT] Failed to load portfolio {portfolioId} from database: {ex.Message}. Using default portfolio.");
            return new Portfolio();
        }
    }

    private void LoadPendingOrdersFromDatabase(Guid portfolioId)
    {
        try
        {
            var repository = _repositoryFactory();
            var allOrders = repository.GetAllOrdersAsync(portfolioId).GetAwaiter().GetResult();
            
            // Load only active orders (Open, PartiallyFilled)
            var pendingOrders = allOrders.Where(o => o.IsActive).ToList();
            
            lock (_gate)
            {
                if (!_ordersByPortfolio.TryGetValue(portfolioId, out var list))
                {
                    list = new List<Order>();
                    _ordersByPortfolio[portfolioId] = list;
                }
                foreach (var order in pendingOrders)
                {
                    list.Add(order);
                    _symbols.Add(order.Symbol);
                }
            }
            
            Console.WriteLine($"[INIT] Loaded {pendingOrders.Count} pending orders from database for portfolio {portfolioId}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[INIT] Failed to load pending orders from database: {ex.Message}");
        }
    }

    // ---- Public API (sync) ----

    public void SendOrder(Order order)
    {
        Validate(order);
        
        // Check if markets are open for market orders
        if (order.Type == OrderType.Market && !IsMarketOpen())
        {
            throw new InvalidOperationException("❌ Market orders can only be placed during market hours (9:30 AM - 4:00 PM ET). Use limit orders for after-hours trading - they will be queued and execute when markets open if your price is hit.");
        }
        
        // Validate margin requirements for short selling
        if (order.Side == OrderSide.Sell && _settings.MarginSettings.ShortSellingEnabled)
        {
            ValidateShortSellingRequirements(order);
        }
        
        // Risk management checks (portfolio-scoped)
        ValidateRiskManagement(order);
        
        lock (_gate)
        {
            if (!_portfolios.ContainsKey(order.PortfolioId))
            {
                _portfolios[order.PortfolioId] = LoadPortfolioFromDatabase(order.PortfolioId);
                _ordersByPortfolio[order.PortfolioId] = new List<Order>();
            }
            order.MarkOpen();
            _ordersByPortfolio[order.PortfolioId].Add(order);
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

    public void CancelOrder(Guid orderId, Guid portfolioId)
    {
        lock (_gate)
        {
            var list = _ordersByPortfolio.TryGetValue(portfolioId, out var l) ? l : null;
            var o = list?.FirstOrDefault(x => x.Id == orderId);
            if (o is null) return;
            o.MarkCancelled("user cancel");
            FinalizeIfClosed(o);
        }
    }

    public bool TryGetOrder(Guid id, out Order? order)
    {
        lock (_gate)
        {
            foreach (var kv in _ordersByPortfolio)
            {
                var found = kv.Value.FirstOrDefault(x => x.Id == id);
                if (found != null) { order = found; return true; }
            }
            order = null;
            return order is not null;
        }
    }

    public IReadOnlyList<Order> GetOrdersSnapshot(Guid? portfolioId = null)
    {
        lock (_gate)
        {
            if (portfolioId.HasValue && _ordersByPortfolio.TryGetValue(portfolioId.Value, out var list))
                return list.ToList();
            // union
            return _ordersByPortfolio.Values.SelectMany(x => x).ToList();
        }
    }

    public IReadOnlyCollection<string> GetSymbolsInUse()
    {
        lock (_gate) return _symbols.ToList().AsReadOnly();
    }

    /// <summary>Poller calls this for each new minute bar.</summary>
    public void OnNewBar(Candle bar)
    {
        Dictionary<Guid, List<Order>> portfolioSnapshots = new();
        lock (_gate)
        {
            foreach (var (pid, list) in _ordersByPortfolio)
            {
                var ss = list.Where(o => o.Symbol.Equals(bar.Symbol, StringComparison.OrdinalIgnoreCase) && o.IsActive).ToList();
                if (ss.Count > 0) portfolioSnapshots[pid] = ss;
            }
        }

        foreach (var kv in portfolioSnapshots)
        foreach (var o in kv.Value)
        {
            // Market-at-next-open path if configured
            if (o.Type == OrderType.Market && _settings.MarketFillMode == MarketFillMode.NextBarOpen)
            {
                // Re-check active state to avoid race with cancellation
                lock (_gate)
                {
                    if (!o.IsActive) continue;
                }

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
                // Re-check active state to avoid race with cancellation
                lock (_gate)
                {
                    if (!o.IsActive) continue;
                }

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
                foreach (var list in _ordersByPortfolio.Values)
                foreach (var o in list.Where(x =>
                        x.Symbol.Equals(bar.Symbol, StringComparison.OrdinalIgnoreCase) &&
                        x.TimeInForce == TimeInForce.Day &&
                        x.IsActive))
                {
                    o.MarkCancelled("day expiry");
                    FinalizeIfClosed(o);
                }
            }
        }
        
        // Additional check: Cancel Day orders that have been active for more than 1 trading day
        // This handles the case where Day orders were placed after hours
        var now = DateTimeOffset.UtcNow;
        var easternTime = TimeZoneInfo.ConvertTimeFromUtc(now.UtcDateTime, TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time"));
        
        lock (_gate)
        {
            foreach (var list in _ordersByPortfolio.Values)
            foreach (var o in list.Where(x => 
                    x.TimeInForce == TimeInForce.Day && 
                    x.IsActive &&
                    x.SubmittedAtUtc.Date < easternTime.Date))
            {
                // If it's a new trading day and the order was submitted on a previous day, cancel it
                o.MarkCancelled("day expiry - crossed trading day");
                FinalizeIfClosed(o);
            }
        }
    }

    // ---- Internals ----

    private static bool IsMarketOpen()
    {
        var now = DateTimeOffset.UtcNow;
        var easternTime = TimeZoneInfo.ConvertTimeFromUtc(now.UtcDateTime, TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time"));
        
        // Check if it's a weekday (Monday = 1, Friday = 5)
        if (easternTime.DayOfWeek < DayOfWeek.Monday || easternTime.DayOfWeek > DayOfWeek.Friday)
        {
            return false;
        }
        
        // Check if it's within market hours (9:30 AM - 4:00 PM ET)
        var marketOpen = new TimeSpan(9, 30, 0); // 9:30 AM
        var marketClose = new TimeSpan(16, 0, 0);  // 4:00 PM
        
        return easternTime.TimeOfDay >= marketOpen && easternTime.TimeOfDay <= marketClose;
    }

    private static void Validate(Order o)
    {
        if (string.IsNullOrWhiteSpace(o.Symbol)) throw new ArgumentException("Symbol is required.", nameof(o.Symbol));
        if (o.Quantity <= 0) throw new ArgumentException("Quantity must be > 0", nameof(o.Quantity));
        if (o.Type is OrderType.Limit or OrderType.StopLimit && o.LimitPrice is null)
            throw new ArgumentException("Limit/StopLimit requires LimitPrice", nameof(o.LimitPrice));
        if (o.Type is OrderType.Stop or OrderType.StopLimit && o.StopPrice is null)
            throw new ArgumentException("Stop/StopLimit requires StopPrice", nameof(o.StopPrice));
    }

    private void ValidateShortSellingRequirements(Order order)
    {
        if (!_settings.MarginSettings.ShortSellingEnabled)
        {
            throw new InvalidOperationException("Short selling is not enabled.");
        }

        // Get current price for margin calculation
        var currentPrice = _quotes.GetLastPriceAsync(order.Symbol).GetAwaiter().GetResult();
        var positionValue = order.Quantity * currentPrice;
        var marginRequired = positionValue * _settings.MarginSettings.InitialMarginShort;
        
        // Check if we have enough buying power
        var currentPrices = new Dictionary<string, decimal> { { order.Symbol, currentPrice } };
        var buyingPower = Portfolio.CalculateBuyingPower(currentPrices, _settings.MarginSettings);
        
        if (buyingPower < marginRequired)
        {
            throw new InvalidOperationException($"Insufficient buying power for short position. Required: {marginRequired:C2}, Available: {buyingPower:C2}");
        }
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
            // Guard: do not fill if the order was cancelled meanwhile
            if (!o.IsActive)
                return;

            // (Optional future: apply settings.SlippageBps to price here)

            var portfolio = _portfolios[o.PortfolioId];
            portfolio.ApplyExecution(o.Side, o.Symbol, price, qty, t, o.Id, _settings.MarginSettings);

            // (Optional future: apply settings.Commission* to Portfolio.Cash here)

            o.ApplyFill(price, qty);
            
            // Save updated position to database
            SavePositionToDatabase(o.PortfolioId, o.Symbol);
        }
    }

    private void SavePositionToDatabase(Guid portfolioId, string symbol)
    {
        try
        {
            var repository = _repositoryFactory();
            
            var portfolio = _portfolios[portfolioId];
            if (portfolio.Positions.TryGetValue(symbol, out var position))
            {
                position.PortfolioId = portfolioId;
                // Upsert: update if exists, otherwise insert
                var existing = repository.GetPositionAsync(portfolioId, symbol).GetAwaiter().GetResult();
                if (existing is null)
                {
                    repository.SavePositionAsync(position).GetAwaiter().GetResult();
                }
                else
                {
                    existing.Quantity = position.Quantity;
                    existing.AveragePrice = position.AveragePrice;
                    repository.UpdatePositionAsync(existing).GetAwaiter().GetResult();
                }
                repository.SaveChangesAsync().GetAwaiter().GetResult();
                Console.WriteLine($"[DB] Upserted position {symbol} (pf={portfolioId}): {position.Quantity} @ {position.AveragePrice:C}");
            }
            else
            {
                // Position was closed (quantity = 0), we might want to remove it from DB
                // For now, just log it
                Console.WriteLine($"[DB] Position {symbol} was closed/removed");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[DB] Failed to save position {symbol}: {ex.Message}");
        }
    }

    private void FinalizeIfClosed(Order o)
    {
        if (!o.IsClosed) return;

        lock (_gate)
        {
            bool stillActiveForSymbol = _ordersByPortfolio.Values.SelectMany(x => x).Any(x =>
                !ReferenceEquals(x, o) &&
                x.Symbol.Equals(o.Symbol, StringComparison.OrdinalIgnoreCase) &&
                x.IsActive);

            if (!stillActiveForSymbol)
                _symbols.Remove(o.Symbol);
        }
    }

    // Risk Management Methods

    private void ValidateRiskManagement(Order order)
    {
        // Get current prices for risk calculations
        var currentPrices = GetCurrentPricesForPortfolio(order.PortfolioId);
        
        // Check position size limits
        var portfolio = _portfolios[order.PortfolioId];
        if (portfolio.ExceedsPositionLimit(order.Symbol, order.Quantity, order.LimitPrice ?? 0, currentPrices, _settings.MarginSettings))
        {
            var maxPositionValue = portfolio.CalculateTotalValue(currentPrices) * _settings.MarginSettings.MaxPositionSizePercent;
            throw new InvalidOperationException($"❌ Position size exceeds limit. Maximum allowed: {maxPositionValue:C2} (10% of account value)");
        }
        
        // Check short exposure limits
        if (order.Side == OrderSide.Sell && portfolio.ExceedsShortExposureLimit(currentPrices, _settings.MarginSettings))
        {
            var maxShortExposure = portfolio.CalculateTotalValue(currentPrices) * _settings.MarginSettings.MaxShortExposurePercent;
            throw new InvalidOperationException($"❌ Short exposure exceeds limit. Maximum allowed: {maxShortExposure:C2} (25% of account value)");
        }
        
        // Check if account is in margin call territory
        if (portfolio.IsMarginCall(currentPrices, _settings.MarginSettings))
        {
            var equityRatio = portfolio.CalculateEquityRatio(currentPrices, _settings.MarginSettings);
            throw new InvalidOperationException($"❌ MARGIN CALL: Account equity ratio is {equityRatio:P1}. Please deposit funds or close positions to meet margin requirements.");
        }
        
        // Check if account needs forced liquidation
        if (portfolio.NeedsForcedLiquidation(currentPrices, _settings.MarginSettings))
        {
            var equityRatio = portfolio.CalculateEquityRatio(currentPrices, _settings.MarginSettings);
            throw new InvalidOperationException($"❌ FORCED LIQUIDATION: Account equity ratio is {equityRatio:P1}. Account will be liquidated to meet margin requirements.");
        }
    }

    private Dictionary<string, decimal> GetCurrentPricesForPortfolio(Guid portfolioId)
    {
        var prices = new Dictionary<string, decimal>();
        
        // Get prices for symbols in this portfolio
        var symbols = _portfolios.TryGetValue(portfolioId, out var p)
            ? p.Positions.Keys
            : Array.Empty<string>();
        foreach (var symbol in symbols)
        {
            try
            {
                var price = _quotes.GetLastPriceAsync(symbol).GetAwaiter().GetResult();
                prices[symbol] = price;
            }
            catch
            {
                // If we can't get price, skip this symbol
                Console.WriteLine($"[RISK] Could not get current price for {symbol}");
            }
        }
        
        return prices;
    }

    // Check for margin calls and forced liquidation (called periodically)
    public void CheckRiskManagement()
    {
        foreach (var (pid, portfolio) in _portfolios.ToList())
        {
            var currentPrices = GetCurrentPricesForPortfolio(pid);
            if (currentPrices.Count == 0) continue;

            // Check for forced liquidation
            if (portfolio.NeedsForcedLiquidation(currentPrices, _settings.MarginSettings))
            {
                Console.WriteLine($"[RISK] FORCED LIQUIDATION TRIGGERED for portfolio {pid}!");
                PerformForcedLiquidation(pid, currentPrices);
                continue;
            }

            // Check for margin call
            if (portfolio.IsMarginCall(currentPrices, _settings.MarginSettings))
            {
                var equityRatio = portfolio.CalculateEquityRatio(currentPrices, _settings.MarginSettings);
                Console.WriteLine($"[RISK] MARGIN CALL (pf={pid}): Equity ratio is {equityRatio:P1}");
            }
        }
    }

    private void PerformForcedLiquidation(Guid portfolioId, Dictionary<string, decimal> currentPrices)
    {
        var portfolio = _portfolios[portfolioId];
        var positionsToLiquidate = portfolio.GetPositionsForLiquidation(currentPrices, _settings.MarginSettings);
        
        Console.WriteLine($"[RISK] Liquidating {positionsToLiquidate.Count} positions (pf={portfolioId})");
        
        foreach (var (symbol, quantity) in positionsToLiquidate)
        {
            try
            {
                // Create a market order to close the position
                var order = new Order
                {
                    Id = Guid.NewGuid(),
                    PortfolioId = portfolioId,
                    Symbol = symbol,
                    Side = quantity > 0 ? OrderSide.Sell : OrderSide.Buy, // Opposite of current position
                    Type = OrderType.Market,
                    Quantity = Math.Abs(quantity),
                    LimitPrice = null, // Market order
                    StopPrice = null, // No stop price
                    TimeInForce = TimeInForce.Day,
                    SubmittedAtUtc = DateTimeOffset.UtcNow
                };
                
                // Execute the liquidation order
                order.MarkOpen();
                var price = currentPrices[symbol];
                ExecuteFill(order, DateTimeOffset.UtcNow, price, Math.Abs(quantity));
                
                Console.WriteLine($"[RISK] Liquidated {Math.Abs(quantity)} shares of {symbol} at {price:C}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[RISK] Failed to liquidate {symbol}: {ex.Message}");
            }
        }
    }

    // Public helpers for controllers/services
    public Portfolio GetPortfolio(Guid portfolioId)
    {
        lock (_gate)
        {
            if (!_portfolios.ContainsKey(portfolioId))
            {
                _portfolios[portfolioId] = LoadPortfolioFromDatabase(portfolioId);
                _ordersByPortfolio[portfolioId] = new List<Order>();
            }
            return _portfolios[portfolioId];
        }
    }

    public IReadOnlyList<Guid> GetPortfolioIds()
    {
        lock (_gate) return _portfolios.Keys.ToList();
    }
}
