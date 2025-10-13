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
        // brief cache
        lock (_gate)
        {
            if (_cache.TryGetValue(symbol, out var item) && DateTimeOffset.UtcNow - item.ts < _ttl)
            {
                return item.price;
            }
        }

        // 1) Try latest trade
        try
        {
            var tradeUrl = $"https://data.alpaca.markets/v2/stocks/{Uri.EscapeDataString(symbol)}/trades/latest?feed=iex";
            using var tradeReq = new HttpRequestMessage(HttpMethod.Get, tradeUrl);
            tradeReq.Headers.Add("APCA-API-KEY-ID", _key);
            tradeReq.Headers.Add("APCA-API-SECRET-KEY", _secret);
            using var tradeResp = await _http.SendAsync(tradeReq, ct);
            if (tradeResp.IsSuccessStatusCode)
            {
                var json = await tradeResp.Content.ReadAsStringAsync(ct);
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("trade", out var trade) && trade.ValueKind == JsonValueKind.Object)
                {
                    var pEl = trade.GetProperty("p");
                    var price = pEl.ValueKind == JsonValueKind.String
                        ? decimal.Parse(pEl.GetString()!, CultureInfo.InvariantCulture)
                        : pEl.GetDecimal();
                    lock (_gate) { _cache[symbol] = (DateTimeOffset.UtcNow, price); }
                    return price;
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[AlpacaQuoteProvider] Latest trade failed for {symbol}: {ex.Message}");
        }

        // 2) Try latest quote (midpoint of bid/ask; or ask if available)
        try
        {
            var quoteUrl = $"https://data.alpaca.markets/v2/stocks/{Uri.EscapeDataString(symbol)}/quotes/latest?feed=iex";
            using var quoteReq = new HttpRequestMessage(HttpMethod.Get, quoteUrl);
            quoteReq.Headers.Add("APCA-API-KEY-ID", _key);
            quoteReq.Headers.Add("APCA-API-SECRET-KEY", _secret);
            using var quoteResp = await _http.SendAsync(quoteReq, ct);
            if (quoteResp.IsSuccessStatusCode)
            {
                var json = await quoteResp.Content.ReadAsStringAsync(ct);
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("quote", out var quote) && quote.ValueKind == JsonValueKind.Object)
                {
                    // Prefer ask price; if both present, use midpoint (bp+ap)/2
                    decimal? bp = null, ap = null;
                    if (quote.TryGetProperty("bp", out var bpEl))
                    {
                        bp = bpEl.ValueKind == JsonValueKind.String
                            ? decimal.Parse(bpEl.GetString()!, CultureInfo.InvariantCulture)
                            : bpEl.GetDecimal();
                    }
                    if (quote.TryGetProperty("ap", out var apEl))
                    {
                        ap = apEl.ValueKind == JsonValueKind.String
                            ? decimal.Parse(apEl.GetString()!, CultureInfo.InvariantCulture)
                            : apEl.GetDecimal();
                    }
                    var price = ap.HasValue && bp.HasValue ? (bp.Value + ap.Value) / 2m
                              : ap ?? bp ?? 0m;
                    if (price > 0)
                    {
                        lock (_gate) { _cache[symbol] = (DateTimeOffset.UtcNow, price); }
                        return price;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[AlpacaQuoteProvider] Latest quote failed for {symbol}: {ex.Message}");
        }

        // 3) Fallback: prior close bar (1D close)
        try
        {
            var start = DateTimeOffset.UtcNow.AddDays(-10).ToString("O");
            var barsUrl = $"https://data.alpaca.markets/v2/stocks/{Uri.EscapeDataString(symbol)}/bars?timeframe=1Day&limit=1&adjustment=all&feed=iex&start={Uri.EscapeDataString(start)}";
            using var barsReq = new HttpRequestMessage(HttpMethod.Get, barsUrl);
            barsReq.Headers.Add("APCA-API-KEY-ID", _key);
            barsReq.Headers.Add("APCA-API-SECRET-KEY", _secret);
            using var barsResp = await _http.SendAsync(barsReq, ct);
            if (barsResp.IsSuccessStatusCode)
            {
                var json = await barsResp.Content.ReadAsStringAsync(ct);
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("bars", out var bars) && bars.ValueKind == JsonValueKind.Array && bars.GetArrayLength() > 0)
                {
                    var el = bars[0];
                    var c = el.GetProperty("c").GetDecimal();
                    lock (_gate) { _cache[symbol] = (DateTimeOffset.UtcNow, c); }
                    return c;
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[AlpacaQuoteProvider] Fallback daily bar failed for {symbol}: {ex.Message}");
        }

        throw new InvalidOperationException($"Unable to fetch price for {symbol} from Alpaca.");
    }
}
