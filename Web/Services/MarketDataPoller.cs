using StockSimulator.Domain;
using StockSimulator.Core;
using StockSimulator.Core.Interfaces;
using System.Collections.Concurrent;
using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace StockSimulator.Web.Services;

public sealed class MarketDataPoller : BackgroundService
{
    private readonly ILogger<MarketDataPoller> _log;
    private readonly IPriceProvider _prices;
    private readonly PaperBroker _broker;

    private readonly string _interval = "1Min";
    private readonly Dictionary<string, DateTimeOffset> _last = new(StringComparer.OrdinalIgnoreCase);
    private DateTimeOffset _lastInterestCharge = DateTimeOffset.UtcNow;

    public MarketDataPoller(ILogger<MarketDataPoller> log, IPriceProvider prices, PaperBroker broker)
    {
        _log = log;
        _prices = prices;
        _broker = broker;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _log.LogInformation("MarketDataPoller started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Check if we should charge interest (daily at market close)
                CheckAndChargeInterest();
                
                var symbols = _broker.GetSymbolsInUse();
                foreach (var sym in symbols)
                {
                    await PollSymbol(sym, stoppingToken);
                    await Task.Delay(600, stoppingToken); // spreads the calls a bit
                }
                
                // Check risk management after processing all symbols
                _broker.CheckRiskManagement();
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Polling loop error");
            }

            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
    }

    private async Task PollSymbol(string symbol, CancellationToken ct)
    {
        var bars = await _prices.GetIntradayAsync(symbol, _interval, false, ct);
        if (bars.Count == 0) return;

        var last = _last.TryGetValue(symbol, out var ts) ? ts : DateTimeOffset.MinValue;

        foreach (var b in bars)
        {
            if (b.TimeUtc > last)
            {
                _broker.OnNewBar(b);
                last = b.TimeUtc;
            }
        }


        _last[symbol] = last;
    }

    private void CheckAndChargeInterest()
    {
        var now = DateTimeOffset.UtcNow;
        
        // Charge interest daily at market close (4:00 PM ET)
        var easternTime = TimeZoneInfo.ConvertTimeFromUtc(now.UtcDateTime, TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time"));
        var marketClose = new TimeSpan(16, 0, 0); // 4:00 PM
        
        // Check if it's market close and we haven't charged interest today
        if (easternTime.TimeOfDay >= marketClose && 
            easternTime.Date > _lastInterestCharge.Date)
        {
            _log.LogInformation("Charging daily interest and short borrow fees...");
            
            // Get current prices for short borrow fee calculation
            var currentPrices = new Dictionary<string, decimal>();
            var symbols = _broker.GetSymbolsInUse();
            
            foreach (var symbol in symbols)
            {
                try
                {
                    var bars = _prices.GetIntradayAsync(symbol, _interval, false, CancellationToken.None).GetAwaiter().GetResult();
                    if (bars.Count > 0)
                    {
                        currentPrices[symbol] = bars.Last().Close;
                    }
                }
                catch (Exception ex)
                {
                    _log.LogWarning(ex, "Failed to get current price for {Symbol}", symbol);
                }
            }
            
            // Update interest/fees and charge for all portfolios
            foreach (var pid in _broker.GetPortfolioIds())
            {
                var p = _broker.GetPortfolio(pid);
                p.UpdateAllInterest(new MarginSettings(), currentPrices);
                p.ChargeAccruedInterest();
            }
            
            _lastInterestCharge = now;
        }
    }
}
