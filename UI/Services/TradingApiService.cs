using StockSimulator.Domain;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text;

namespace StockSimulator.UI.Services;

public class TradingApiService
{
    private readonly HttpClient _httpClient;
    private readonly JsonSerializerOptions _jsonOptions;

    public TradingApiService(HttpClient httpClient)
    {
        _httpClient = httpClient;
        _httpClient.BaseAddress = new Uri("http://localhost:5000/");
        
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() }
        };
    }

    // portfolio operations
    public async Task<Portfolio?> GetPortfolioAsync()
    {
        var response = await _httpClient.GetAsync("Portfolio");
        if (response.IsSuccessStatusCode)
        {
            var json = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<Portfolio>(json, _jsonOptions);
        }
        return null;
    }

    public async Task<decimal> GetCashAsync()
    {
        var response = await _httpClient.GetAsync("Cash");
        if (response.IsSuccessStatusCode)
        {
            var json = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<decimal>(json, _jsonOptions);
        }
        return 0;
    }

    // order operations
    public async Task<(Order? Order, string? ErrorMessage)> PlaceOrderAsync(PlaceOrderRequest request)
    {
        var json = JsonSerializer.Serialize(request, _jsonOptions);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        
        var response = await _httpClient.PostAsync("Order", content);
        if (response.IsSuccessStatusCode)
        {
            var responseJson = await response.Content.ReadAsStringAsync();
            return (JsonSerializer.Deserialize<Order>(responseJson, _jsonOptions), null);
        }
        else
        {
            // extract error message from response
            var errorContent = await response.Content.ReadAsStringAsync();
            
            // extract just the first line (the actual error message) from the stack trace
            var firstLine = errorContent.Split('\n').FirstOrDefault()?.Trim();
            if (string.IsNullOrEmpty(firstLine))
            {
                firstLine = "An error occurred while placing the order.";
            }
            
            return (null, firstLine);
        }
    }

    public async Task<List<Order>> GetOrdersAsync()
    {
        var response = await _httpClient.GetAsync("Order");
        if (response.IsSuccessStatusCode)
        {
            var json = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<List<Order>>(json, _jsonOptions) ?? new List<Order>();
        }
        return new List<Order>();
    }

    public async Task<bool> CancelOrderAsync(Guid orderId)
    {
        var response = await _httpClient.DeleteAsync($"Order/{orderId}");
        return response.IsSuccessStatusCode;
    }

    // cash operations
    public async Task<bool> DepositCashAsync(decimal amount)
    {
        var response = await _httpClient.PostAsync($"Cash/deposit?amount={amount}", null);
        return response.IsSuccessStatusCode;
    }

    public async Task<bool> WithdrawCashAsync(decimal amount)
    {
        var response = await _httpClient.PostAsync($"Cash/withdraw?amount={amount}", null);
        return response.IsSuccessStatusCode;
    }

    // market data operations
    public async Task<Dictionary<string, decimal>> GetCurrentPricesAsync()
    {
        try
        {
            var response = await _httpClient.GetAsync("MarketData/prices");
            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadAsStringAsync();
                return JsonSerializer.Deserialize<Dictionary<string, decimal>>(json, _jsonOptions) 
                    ?? new Dictionary<string, decimal>();
            }
            return new Dictionary<string, decimal>();
        }
        catch (Exception)
        {
            // return empty dictionary if request fails (e.g., market closed)
            return new Dictionary<string, decimal>();
        }
    }
}

public class PlaceOrderRequest
{
    public string Symbol { get; set; } = "";
    public OrderSide Side { get; set; }
    public OrderType Type { get; set; }
    public TimeInForce TimeInForce { get; set; } = TimeInForce.Day;
    public decimal Quantity { get; set; }
    public decimal? LimitPrice { get; set; }
    public decimal? StopPrice { get; set; }
}
