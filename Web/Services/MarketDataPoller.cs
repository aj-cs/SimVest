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
                var symbols = _broker.GetSymbolsInUse();
                foreach (var sym in symbols)
                {
                    await PollSymbol(sym, stoppingToken);
                    await Task.Delay(600, stoppingToken); // spreads the calls a bit
                }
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
}
