using Microsoft.AspNetCore.Mvc;
using StockSimulator.Core;
using StockSimulator.Domain;

namespace StockSimulator.Web.Controllers;

[ApiController]
[Route("[controller]")]
public class PortfolioController : ControllerBase
{
    private readonly PaperBroker _broker;
    public PortfolioController(PaperBroker broker) => _broker = broker;

    [HttpGet]
    public Portfolio Get() => _broker.Portfolio;
}

