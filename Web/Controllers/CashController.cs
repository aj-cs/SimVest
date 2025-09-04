using Microsoft.AspNetCore.Mvc;
using StockSimulator.Core;
using StockSimulator.Domain;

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
    public ActionResult<decimal> Get() => _broker.Portfolio.Cash;


    [HttpPost("deposit")]
    public IActionResult Deposit([FromQuery] decimal amount)
    {
        if (amount <= 0)
        {
            return BadRequest("Amount must be > 0");
        }
        _broker.Portfolio.Deposit(amount);
        return Ok(new { _broker.Portfolio.Cash });
    }

    [HttpPost("withdraw")]
    public IActionResult Withdraw([FromQuery] decimal amount)
    {
        if (amount <= 0)
        {
            return BadRequest("Amount must be > 0.");
        }

        try
        {
            _broker.Portfolio.Withdraw(amount);
            return Ok(new { _broker.Portfolio.Cash });
        }

        catch (Exception ex)
        {
            return BadRequest(ex.Message);
        }
    }
}