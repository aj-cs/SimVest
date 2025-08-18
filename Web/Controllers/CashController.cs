using Microsoft.AspNetCore.Mvc;
using StockSimulator.Domain;
using StockSimulator.Web.Services;

namespace StockSimulator.Web.Controllers;

[ApiController]
[Route("[controller]")]
public class CashController : ControllerBase
{
    private readonly PaperBroker _broker;

    public CashController(PaperBroker broker)
    {
        _broker = broker;
    }

    [HttpGet]
    public decimal Get()
    {
        return _broker.Portfolio.Cash;
    }

    [HttpPost("deposit")]
    public void Deposit(decimal amount)
    {
        _broker.Portfolio.Deposit(amount);
    }

    [HttpPost("withdraw")]
    public void Withdraw(decimal amount)
    {
        _broker.Portfolio.Withdraw(amount);
    }
}

