using System.Globalization;
using System.Text.Json;
using StockSimulator.Core.Interfaces;

namespace StockSimulator.Data;

public sealed class AlpacaQuoteProvider : IQuoteProvider
{
    private readonly HttpClient _http;
    private readonly string _key;
    private readonly string _secret;

    private readonly Dictionary<string, (DateTimeOffset ts, decimal price)> _cache
        = new(StringComparer.OrdinalIgnoreCase);
    private readonly TimeSpan _ttl = TimeSpan.FromSeconds(2); //brief cache to not hammer the calls
    private readonly object _gate = new();

    public AlpacaQuoteProvider(HttpClient http, string key, string secret)
    {
        _http = http;
        _key = key;
        _secret = secret;
    }

    public async Task<decimal> GetLastPriceAsync(string symbol, CancellationToken ct = default)
    {
        lock (_gate)
        {
            if (_cache.TryGetValue(symbol, out var item) && DateTimeOffset.UtcNow - item.ts < _ttl)
            {
                return item.price;
            }
        }

        // Latest trade price
        // GET https://data.alpaca/markets/v2/stocks/{symbol}/trades/latest?feed=iex
        var url = $"https://data.alpaca.markets/v2/stocks/{Uri.EscapeDataString(symbol)}/trades/latest?feed=iex";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("APCA-API-KEY-ID", _key);
        request.Headers.Add("APCA-API-SECRET-ID", _secret);

        using var response = await _http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);

        if (!doc.RootElement.TryGetProperty("trade", out var trade) || trade.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException("Alpaca: 'trade' missing.");
        }

        //trade.p = price
        var price = trade.GetProperty("p").ValueKind == JsonValueKind.String
            ? decimal.Parse(trade.GetProperty("p").GetString()!, CultureInfo.InvariantCulture)
            : trade.GetProperty("p").GetDecimal();

        lock (_gate)
        {
            _cache[symbol] = (DateTimeOffset.UtcNow, price);
        }
        return price;
    }
}
