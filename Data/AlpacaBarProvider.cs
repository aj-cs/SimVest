using System.Globalization;
using System.Text.Json;
using StockSimulator.Core.Interfaces;
using StockSimulator.Domain;

namespace StockSimulator.Data;

public sealed class AlpacaBarProvider : IPriceProvider
{
    private readonly HttpClient _http;
    private readonly string _key;
    private readonly string _secret;

    public AlpacaBarProvider(HttpClient http, string keyId, string secretKey)
    {
        _http = http;
        _key = keyId;
        _secret = secretKey;
    }

    public async Task<IReadOnlyList<Candle>> GetIntradayAsync(
        string symbol, string interval, bool extendedHours = false, CancellationToken ct = default)
    {
        // Alpaca bars endpoint (IEX on free plan). Example:
        // GET https://data.alpaca.markets/v2/stocks/{symbol}/bars?timeframe=1Min&limit=500&adjustment=all&feed=iex
        // ISO 8601 start time (round-trip)
        var start = DateTimeOffset.UtcNow.AddDays(-2).ToString("O");
        var url = $"https://data.alpaca.markets/v2/stocks/{Uri.EscapeDataString(symbol)}/bars" +
                  $"?timeframe={Uri.EscapeDataString(interval)}&limit=500&adjustment=all&feed=iex&start={Uri.EscapeDataString(start)}";

        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Add("APCA-API-KEY-ID", _key);
        req.Headers.Add("APCA-API-SECRET-KEY", _secret);

        using var resp = await _http.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();

        var json = await resp.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);

        if (!doc.RootElement.TryGetProperty("bars", out var bars) || bars.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException("Alpaca: 'bars' array missing.");

        var list = new List<Candle>(bars.GetArrayLength());

        foreach (var el in bars.EnumerateArray())
        {
            var tIso = el.GetProperty("t").GetString()!;
            var tUtc = DateTimeOffset.Parse(tIso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);

            decimal o = el.GetProperty("o").GetDecimal();
            decimal h = el.GetProperty("h").GetDecimal();
            decimal l = el.GetProperty("l").GetDecimal();
            decimal c = el.GetProperty("c").GetDecimal();
            long v = el.GetProperty("v").GetInt64();

            var tod = tUtc.TimeOfDay;
            bool isRegular = tod >= new TimeSpan(13, 30, 0) && tod < new TimeSpan(20, 0, 0);

            list.Add(new Candle(tUtc, o, h, l, c, v, symbol, interval, isRegular));
        }

        list.Sort((a, b) => a.TimeUtc.CompareTo(b.TimeUtc));
        return list;
    }
}
