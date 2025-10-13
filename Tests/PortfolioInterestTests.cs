using FluentAssertions;
using StockSimulator.Domain;

namespace StockSimulator.Tests;

public class PortfolioInterestTests
{
    [Fact]
    public void ChargeAccruedInterestDeductsCashResetsAccruals()
    {
        var portfolio = new Portfolio { Cash = 1000m };
        var p = portfolio.GetOrAddPosition("MSFT");
        p.BorrowedAmount = 100m;
        p.AccruedInterest = 5m;
        p.AccruedShortBorrowFees = 2m;

        portfolio.ChargeAccruedInterest();
        portfolio.Cash.Should().Be(993m);
        p.AccruedInterest.Should().Be(0m);
        p.AccruedShortBorrowFees.Should().Be(0m);
    }
}



