using Microsoft.AspNetCore.Mvc;
using StockSimulator.Core;
using StockSimulator.Core.Interfaces;

namespace StockSimulator.Web.Controllers;

[ApiController]
[Route("[controller]")]
public class MarketDataController : ControllerBase
{
    private readonly PaperBroker _broker;
    private readonly IQuoteProvider _quoteProvider;

    public MarketDataController(PaperBroker broker, IQuoteProvider quoteProvider)
    {
        _broker = broker;
        _quoteProvider = quoteProvider;
    }

    [HttpGet("prices")]
    public async Task<ActionResult<Dictionary<string, decimal>>> GetCurrentPrices([FromQuery] string[]? symbols = null)
    {
        try
        {
            // if no symbols provided, get prices for all positions in portfolio
            var symbolsToFetch = symbols?.ToList() ?? _broker.Portfolio.Positions.Keys.ToList();

            if (!symbolsToFetch.Any())
            {
                return Ok(new Dictionary<string, decimal>());
            }

            var prices = new Dictionary<string, decimal>();

            // fetch prices for each symbol
            foreach (var symbol in symbolsToFetch)
            {
                try
                {
                    var price = await _quoteProvider.GetLastPriceAsync(symbol);
                    prices[symbol] = price;
                }
                catch (Exception ex)
                {
                    // log but don't fail the entire request if one symbol fails
                    Console.WriteLine($"Failed to get price for {symbol}: {ex.Message}");
                }
            }

            return Ok(prices);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.Message });
        }
    }
}






