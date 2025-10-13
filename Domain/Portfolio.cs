using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace StockSimulator.Domain;

public sealed class Portfolio
{
    public decimal Cash { get; set; } = 100_000m; // seed
    public decimal BorrowedCash { get; set; } = 0m; // amount borrowed for margin
    public decimal ShortProceeds { get; set; } = 0m; // proceeds from short sales (held as collateral)

    public IReadOnlyDictionary<string, Position> Positions
    {
        get => _positions;
        set
        {
            _positions.Clear();
            if (value != null)
            {
                foreach (var kvp in value)
                {
                    _positions.TryAdd(kvp.Key, kvp.Value);
                }
            }
        }
    }
    public List<Execution> TradeHistory { get; set; } = new();

    private readonly ConcurrentDictionary<string, Position> _positions = new();

    public Position GetOrAddPosition(string symbol) => _positions.GetOrAdd(symbol, s => new Position(s));

    public void Deposit(decimal amount) => Cash += amount;

    public void Withdraw(decimal amount)
    {
        if (amount > Cash)
        {
            throw new InvalidOperationException("Insufficient cash.");
        }
        Cash -= amount;
    }

    public Execution ApplyExecution(OrderSide side, string symbol, decimal price, decimal quantity, DateTimeOffset timeUtc, Guid orderId, MarginSettings? marginSettings = null)
    {
        var cost = price * quantity;
        var position = GetOrAddPosition(symbol);
        var oldQuantity = position.Quantity;

        if (side == OrderSide.Buy)
        {
            // buying logic
            if (oldQuantity < 0)
            {
                // closing short position or reducing short
                var shortReduction = Math.Min(Math.Abs(oldQuantity), quantity);
                var newLongQuantity = quantity - shortReduction;

                // return short proceeds for closed portion
                var shortProceedsReturned = shortReduction * price;
                ShortProceeds -= shortProceedsReturned;
                Cash += shortProceedsReturned;

                // for new long portion, need cash
                if (newLongQuantity > 0)
                {
                    var newLongCost = newLongQuantity * price;
                    if (newLongCost > Cash)
                    {
                        throw new InvalidOperationException("Insufficient cash for new long position.");
                    }
                    Cash -= newLongCost;
                }
            }
            else
            {
                // opening new long or adding to existing long
                if (cost > Cash)
                {
                    // try to borrow on margin if enabled
                    if (marginSettings?.MarginEnabled == true)
                    {
                        var marginRequired = cost * marginSettings.InitialMarginLong;
                        if (marginRequired > Cash)
                        {
                            throw new InvalidOperationException("Insufficient cash and margin for long position.");
                        }

                        var borrowedAmount = cost - marginRequired;
                        Cash -= marginRequired;
                        BorrowedCash += borrowedAmount;
                        position.BorrowedAmount += borrowedAmount;
                    }
                    else
                    {
                        throw new InvalidOperationException("Insufficient cash.");
                    }
                }
                else
                {
                    Cash -= cost;
                }
            }
        }
        else
        {
            // selling logic
            if (oldQuantity > 0)
            {
                // closing long position or reducing long
                var longReduction = Math.Min(oldQuantity, quantity);
                var newShortQuantity = quantity - longReduction;

                // return cash for closed long portion
                var longProceeds = longReduction * price;
                Cash += longProceeds;

                // for new short portion, need to hold proceeds as collateral
                if (newShortQuantity > 0)
                {
                    var shortProceeds = newShortQuantity * price;
                    ShortProceeds += shortProceeds;
                }
            }
            else
            {
                // opening new short or adding to existing short
                var shortProceeds = cost;
                ShortProceeds += shortProceeds;

                // for short positions, we need to check if we need to borrow
                // only borrow if we don't have enough cash for the margin requirement
                if (marginSettings?.MarginEnabled == true)
                {
                    var marginRequired = cost * marginSettings.InitialMarginShort;
                    if (marginRequired > Cash)
                    {
                        // need to borrow the difference
                        var borrowedAmount = marginRequired - Cash;
                        Cash = 0m; // use all available cash
                        BorrowedCash += borrowedAmount;
                        position.BorrowedAmount += borrowedAmount;
                    }
                    else
                    {
                        // have enough cash, no borrowing needed
                        Cash -= marginRequired;
                    }
                }
            }
        }

        // update position
        position.ApplyExecution(side, price, quantity);

        var e = new Execution(orderId, symbol, timeUtc, price, quantity);
        TradeHistory.Add(e);

        return e;
    }

    // calculate total account value
    public decimal CalculateTotalValue(Dictionary<string, decimal> currentPrices)
    {
        var totalValue = Cash + ShortProceeds - BorrowedCash;

        foreach (var position in _positions.Values)
        {
            if (position.Quantity != 0 && currentPrices.TryGetValue(position.Symbol, out var price))
            {
                totalValue += position.CalculateMarketValue(price);
            }
        }

        return totalValue;
    }

    // calculate total margin requirement
    public decimal CalculateTotalMarginRequirement(Dictionary<string, decimal> currentPrices, MarginSettings settings)
    {
        var totalMargin = 0m;

        foreach (var position in _positions.Values)
        {
            if (position.Quantity != 0 && currentPrices.TryGetValue(position.Symbol, out var price))
            {
                totalMargin += position.CalculateMarginRequirement(price, settings);
            }
        }

        return totalMargin;
    }

    // calculate total maintenance margin requirement
    public decimal CalculateTotalMaintenanceMargin(Dictionary<string, decimal> currentPrices, MarginSettings settings)
    {
        var totalMaintenanceMargin = 0m;

        foreach (var position in _positions.Values)
        {
            if (position.Quantity != 0 && currentPrices.TryGetValue(position.Symbol, out var price))
            {
                totalMaintenanceMargin += position.CalculateMaintenanceMargin(price, settings);
            }
        }

        return totalMaintenanceMargin;
    }

    // check if account meets margin requirements
    public bool MeetsMarginRequirements(Dictionary<string, decimal> currentPrices, MarginSettings settings)
    {
        var totalValue = CalculateTotalValue(currentPrices);
        var maintenanceMargin = CalculateTotalMaintenanceMargin(currentPrices, settings);

        return totalValue >= maintenanceMargin + settings.MinimumMaintenanceMargin;
    }

    // calculate buying power (available margin pre much)
    public decimal CalculateBuyingPower(Dictionary<string, decimal> currentPrices, MarginSettings settings)
    {
        var totalValue = CalculateTotalValue(currentPrices);
        var marginRequirement = CalculateTotalMarginRequirement(currentPrices, settings);

        return Math.Max(0, totalValue - marginRequirement);
    }

    // charge accrued interest and short borrow fees from cash
    public void ChargeAccruedInterest()
    {
        var totalInterest = 0m;
        var totalShortBorrowFees = 0m;

        // collect all accrued interest and short borrow fees from positions
        foreach (var position in _positions.Values)
        {
            if (position.AccruedInterest > 0)
            {
                totalInterest += position.AccruedInterest;
                position.AccruedInterest = 0m; // Reset after charging
            }

            if (position.AccruedShortBorrowFees > 0)
            {
                totalShortBorrowFees += position.AccruedShortBorrowFees;
                position.AccruedShortBorrowFees = 0m; // Reset after charging
            }
        }

        var totalFees = totalInterest + totalShortBorrowFees;

        // deduct all fees from cash
        if (totalFees > 0)
        {
            Cash -= totalFees;
            Console.WriteLine($"[FEES] Charged ${totalInterest:F2} interest + ${totalShortBorrowFees:F2} short borrow fees = ${totalFees:F2} total. New cash: ${Cash:F2}");
        }
    }

    // update interest and short borrow fees for all positions
    public void UpdateAllInterest(MarginSettings settings, Dictionary<string, decimal> currentPrices)
    {
        foreach (var position in _positions.Values)
        {
            // update margin interest (for borrowed cash)
            position.UpdateAccruedInterest(settings);

            // update short borrow fees (for borrowed shares)
            if (position.IsShort && currentPrices.TryGetValue(position.Symbol, out var price))
            {
                position.UpdateShortBorrowFees(settings, price);
            }
        }
    }

    // Risk Management Methods

    // calculate equity ratio (equity / total value)
    public decimal CalculateEquityRatio(Dictionary<string, decimal> currentPrices, MarginSettings settings)
    {
        var totalValue = CalculateTotalValue(currentPrices);
        var totalDebt = BorrowedCash + ShortProceeds; // Total borrowed amounts

        if (totalValue <= 0) return 0m;

        var equity = totalValue - totalDebt;
        return equity / totalValue;
    }

    // check if account is in margin call territory
    public bool IsMarginCall(Dictionary<string, decimal> currentPrices, MarginSettings settings)
    {
        var equityRatio = CalculateEquityRatio(currentPrices, settings);
        return equityRatio <= settings.MarginCallThreshold;
    }

    // check if account needs forced liquidation
    public bool NeedsForcedLiquidation(Dictionary<string, decimal> currentPrices, MarginSettings settings)
    {
        var equityRatio = CalculateEquityRatio(currentPrices, settings);
        return equityRatio <= settings.ForcedLiquidationThreshold;
    }

    // check if position size exceeds limits
    public bool ExceedsPositionLimit(string symbol, decimal quantity, decimal price, Dictionary<string, decimal> currentPrices, MarginSettings settings)
    {
        var totalValue = CalculateTotalValue(currentPrices);
        var positionValue = Math.Abs(quantity) * price;
        var maxPositionValue = totalValue * settings.MaxPositionSizePercent;

        return positionValue > maxPositionValue;
    }

    // check if short exposure exceeds limits
    public bool ExceedsShortExposureLimit(Dictionary<string, decimal> currentPrices, MarginSettings settings)
    {
        var totalValue = CalculateTotalValue(currentPrices);
        var shortExposure = 0m;

        foreach (var position in _positions.Values)
        {
            if (position.IsShort && currentPrices.TryGetValue(position.Symbol, out var price))
            {
                shortExposure += Math.Abs(position.Quantity) * price;
            }
        }

        var maxShortExposure = totalValue * settings.MaxShortExposurePercent;
        return shortExposure > maxShortExposure;
    }

    // get positions to liquidate for forced liquidation (prioritize by loss)
    public List<(string Symbol, decimal Quantity)> GetPositionsForLiquidation(Dictionary<string, decimal> currentPrices, MarginSettings settings)
    {
        var positionsToLiquidate = new List<(string Symbol, decimal Quantity)>();
        var totalValue = CalculateTotalValue(currentPrices);
        var targetReduction = totalValue * 0.5m; // Liquidate 50% of positions

        // sort positions by unrealized loss (worst first)
        var positionsWithLoss = new List<(string Symbol, Position Position, decimal Loss)>();

        foreach (var position in _positions.Values)
        {
            if (position.Quantity != 0 && currentPrices.TryGetValue(position.Symbol, out var price))
            {
                var loss = position.CalculateUnrealizedPnL(price);
                positionsWithLoss.Add((position.Symbol, position, loss));
            }
        }

        // sort by loss (worst first)
        positionsWithLoss.Sort((a, b) => a.Loss.CompareTo(b.Loss));

        var remainingReduction = targetReduction;
        foreach (var (symbol, position, loss) in positionsWithLoss)
        {
            if (remainingReduction <= 0) break;

            var positionValue = Math.Abs(position.Quantity) * currentPrices[symbol];
            var quantityToLiquidate = Math.Min(position.AbsoluteQuantity,
                Math.Ceiling(remainingReduction / currentPrices[symbol]));

            if (quantityToLiquidate > 0)
            {
                positionsToLiquidate.Add((symbol, quantityToLiquidate));
                remainingReduction -= quantityToLiquidate * currentPrices[symbol];
            }
        }

        return positionsToLiquidate;
    }

}
