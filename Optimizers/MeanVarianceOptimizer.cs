using System.Linq;
using StockSimulator.Core;
using StockSimulator.Core.Interfaces;


namespace StockSimulator.Optimizers;

public class MeanVarianceOptimizer : IOptimizer
{
    public Dictionary<string, decimal> Optimize(Dictionary<string, decimal> expectedReturns,
            Dictionary<(string, string), decimal> covariance, decimal riskAversion)
    {
        int n = expectedReturns.Count;
        return expectedReturns.Keys.ToDictionary(k => k, _ => 1m / n);
    }
}

