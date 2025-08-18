using StockSimulator.Domain;
using StockSimulator.Core.Interfaces;
using System.Collections.Concurrent;
using System.Threading.Channels;

namespace StockSimulator.Web.Services;

public sealed class MarketDataPoller : BackgroundService
{
    private readonly IQuoteProvider _quoteProvider;
    private readonly Channel<decimal> _channel;
    private readonly ConcurrentDictionary<string, List<Channel<decimal>>> _subscribers = new();

    public MarketDataPoller(IQuoteProvider quoteProvider)
    {
        _quoteProvider = quoteProvider;
        _channel = Channel.CreateUnbounded<decimal>();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(1000, stoppingToken);
            var price = await _quoteProvider.GetQuoteAsync("SPY");
            await _channel.Writer.WriteAsync(price.Last, stoppingToken);
        }
    }

    public ChannelReader<decimal> Subscribe(string symbol)
    {
        var channel = Channel.CreateUnbounded<decimal>();
        _subscribers.AddOrUpdate(symbol, new List<Channel<decimal>> { channel }, (_, list) =>
        {
            list.Add(channel);
            return list;
        });

        return channel.Reader;
    }
}
