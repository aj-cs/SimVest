using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Alpaca.Markets;
using StockSimulator.Core.Interfaces;
using StockSimulator.Domain;

namespace StockSimulator.Data;

public class AlpacaBarProvider : IPriceProvider
{
    private readonly IAlpacaDataClient _client;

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
        var tf = interval; // expect "1Min","5Min",...
        var url = $"https://data.alpaca.markets/v2/stocks/{Uri.EscapeDataString(symbol)}/bars" +
                  $"?timeframe={Uri.EscapeDataString(tf)}&limit=500&adjustment=all&feed=iex";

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
            // fields: t (ISO time, UTC), o,h,l,c (decimal), v (long)
            var tIso = el.GetProperty("t").GetString()!;
            var tUtc = DateTimeOffset.Parse(tIso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);

            var o = el.GetProperty("o").GetDecimal();
            var h = el.GetProperty("h").GetDecimal();
            var l = el.GetProperty("l").GetDecimal();
            var c = el.GetProperty("c").GetDecimal();
            var v = el.GetProperty("v").GetInt64();

            // Compute IsRegular from UTC time ~ 13:30–20:00 UTC for 9:30–16:00 ET (DST not exact; good enough for v1)
            var tod = tUtc.TimeOfDay;
            var isRegular = tod >= new TimeSpan(13, 30, 0) && tod < new TimeSpan(20, 0, 0);

            list.Add(new Candle(tUtc, o, h, l, c, v, symbol, interval, isRegular));
        }

        // Already ascending; sort anyway
        list.Sort((a, b) => a.TimeUtc.CompareTo(b.TimeUtc));
        return list;
    }
}


public static class Json
{
    private static readonly JsonSerializerOptions _options = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        WriteIndented = true,
    };

    static Json()
    {
        _options.Converters.Add(new JsonStringEnumConverter());
    }
    public static T Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, _options);
    public static string Serialize<T>(T obj) => JsonSerializer.Serialize<T>(obj, _options);
}
