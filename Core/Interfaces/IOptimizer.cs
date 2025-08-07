namespace StockSimulator.Core.Interfaces;
/// Computes portfolio weights given expected returns and covariance.
public interface IOptimizer
{
    Dictionary<string, decimal> Optimize(Dictionary<string, decimal> expectedReturns,
            Dictionary<(string, string), decimal> covariance, decimal riskAversion);
}
