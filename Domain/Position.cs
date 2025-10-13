namespace StockSimulator.Domain;

public class Position
{
    public Guid PortfolioId { get; set; }
    public string Symbol { get; set; } = string.Empty;
    public decimal Quantity { get; set; } // Can be negative (short positions)
    public decimal AveragePrice { get; set; } // Volume weighted price average
    
    // Margin and borrowing tracking
    public decimal BorrowedAmount { get; set; } = 0m; // Amount borrowed for this position
    public DateTimeOffset LastInterestCalculation { get; set; } = DateTimeOffset.UtcNow;
    public decimal AccruedInterest { get; set; } = 0m; // Interest accrued on borrowed amount
    
    // Short borrowing fees (separate from margin interest)
    public decimal AccruedShortBorrowFees { get; set; } = 0m; // Fees for borrowing shares
    public DateTimeOffset LastShortBorrowCalculation { get; set; } = DateTimeOffset.UtcNow;
    
    public bool IsShort => Quantity < 0;
    public bool IsLong => Quantity > 0;
    public decimal AbsoluteQuantity => Math.Abs(Quantity);

    public Position() { } // Parameterless constructor for deserialization
    
    public Position(string symbol) => Symbol = symbol;
    
    // Constructor for loading from database
    public Position(string symbol, decimal quantity, decimal averagePrice) : this(symbol)
    {
        Quantity = quantity;
        AveragePrice = averagePrice;
    }

    public void ApplyExecution(OrderSide side, decimal execPrice, decimal execQuantity)
    {
        var oldQuantity = Quantity;
        var newQuantity = side == OrderSide.Buy ? Quantity + execQuantity : Quantity - execQuantity;

        // Handle average price calculation for different scenarios
        if (newQuantity == 0)
        {
            // Position closed
            AveragePrice = 0m;
            ResetInterest(); // Reset interest when position is closed
        }
        else if ((oldQuantity > 0 && newQuantity > 0) || (oldQuantity < 0 && newQuantity < 0))
        {
            // Same direction (adding to long or adding to short)
            AveragePrice = ((Math.Abs(oldQuantity) * AveragePrice) + (execQuantity * execPrice)) / Math.Abs(newQuantity);
        }
        else if ((oldQuantity > 0 && newQuantity < 0) || (oldQuantity < 0 && newQuantity > 0))
        {
            // Position flip (long to short or short to long)
            AveragePrice = execPrice;
        }
        else if (oldQuantity == 0)
        {
            // Opening new position
            AveragePrice = execPrice;
        }

        // Note: BorrowedAmount is set by the Portfolio.ApplyExecution method
        // based on actual margin requirements, not automatically for all shorts

        Quantity = newQuantity;
    }

    // Method to restore position from database
    public void RestoreFromDatabase(decimal quantity, decimal averagePrice)
    {
        Quantity = quantity;
        AveragePrice = averagePrice;
    }

    // Calculate margin requirement for this position
    public decimal CalculateMarginRequirement(decimal currentPrice, MarginSettings settings)
    {
        if (Quantity == 0) return 0m;
        
        var positionValue = Math.Abs(Quantity) * currentPrice;
        var marginRate = IsShort ? settings.InitialMarginShort : settings.InitialMarginLong;
        return positionValue * marginRate;
    }

    // Calculate maintenance margin requirement
    public decimal CalculateMaintenanceMargin(decimal currentPrice, MarginSettings settings)
    {
        if (Quantity == 0) return 0m;
        
        var positionValue = Math.Abs(Quantity) * currentPrice;
        return positionValue * settings.MaintenanceMargin;
    }

    // Calculate current market value of position
    public decimal CalculateMarketValue(decimal currentPrice)
    {
        return Quantity * currentPrice;
    }

    // Calculate unrealized P&L
    public decimal CalculateUnrealizedPnL(decimal currentPrice)
    {
        if (Quantity == 0) return 0m;
        
        var currentValue = CalculateMarketValue(currentPrice);
        var costBasis = Quantity * AveragePrice;
        return currentValue - costBasis;
    }

    // Update accrued interest with compound interest (for borrowed cash)
    public void UpdateAccruedInterest(MarginSettings settings)
    {
        if (BorrowedAmount <= 0) return;
        
        var now = DateTimeOffset.UtcNow;
        var daysSinceLastUpdate = (now - LastInterestCalculation).TotalDays;
        
        if (daysSinceLastUpdate <= 0) return;
        
        // Calculate daily interest rate (use margin interest rate for borrowed cash)
        var dailyRate = settings.MarginInterestRate / 365;
        
        // Compound interest calculation: A = P(1 + r)^t
        // Where P = principal (BorrowedAmount), r = daily rate, t = days
        var compoundFactor = Math.Pow(1 + (double)dailyRate, daysSinceLastUpdate);
        var newTotalDebt = BorrowedAmount * (decimal)compoundFactor;
        
        // The interest is the difference between new total and original borrowed amount
        var newInterest = newTotalDebt - BorrowedAmount;
        
        AccruedInterest += newInterest;
        LastInterestCalculation = now;
        
        Console.WriteLine($"[INTEREST] {Symbol}: Borrowed ${BorrowedAmount:F2}, Interest accrued: ${newInterest:F2}, Total debt: ${newTotalDebt:F2}");
    }

    // Update short borrowing fees (for borrowing shares)
    public void UpdateShortBorrowFees(MarginSettings settings, decimal currentPrice)
    {
        if (!IsShort || Quantity == 0) return;
        
        var now = DateTimeOffset.UtcNow;
        var daysSinceLastUpdate = (now - LastShortBorrowCalculation).TotalDays;
        
        if (daysSinceLastUpdate <= 0) return;
        
        // Calculate daily short borrow rate
        var dailyRate = settings.ShortBorrowRate / 365;
        
        // Calculate position value for fee calculation
        var positionValue = Math.Abs(Quantity) * currentPrice;
        
        // Calculate compound fees: A = P(1 + r)^t
        var compoundFactor = Math.Pow(1 + (double)dailyRate, daysSinceLastUpdate);
        var newTotalFees = positionValue * (decimal)compoundFactor;
        
        // The fees are the difference between new total and original position value
        var newFees = newTotalFees - positionValue;
        
        AccruedShortBorrowFees += newFees;
        LastShortBorrowCalculation = now;
        
        Console.WriteLine($"[SHORT BORROW] {Symbol}: Position value ${positionValue:F2}, Borrow fees accrued: ${newFees:F2}, Total fees: ${AccruedShortBorrowFees:F2}");
    }

    // Reset interest calculation (called when position is closed)
    public void ResetInterest()
    {
        AccruedInterest = 0m;
        BorrowedAmount = 0m;
        LastInterestCalculation = DateTimeOffset.UtcNow;
        
        // Also reset short borrow fees
        AccruedShortBorrowFees = 0m;
        LastShortBorrowCalculation = DateTimeOffset.UtcNow;
    }
}
