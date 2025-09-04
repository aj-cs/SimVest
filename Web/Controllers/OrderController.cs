using Microsoft.AspNetCore.Mvc;
using StockSimulator.Core;
using StockSimulator.Domain;

namespace StockSimulator.Web.Controllers;

[ApiController]
[Route("[controller]")]
public class OrderController : ControllerBase
{
    private readonly PaperBroker _broker;
    public OrderController(PaperBroker broker) => _broker = broker;

    [HttpPost]
    public ActionResult<Order> Post([FromBody] Order order)
    {
        if (string.IsNullOrWhiteSpace(order.Symbol)) return BadRequest("Symbol is required.");
        if (order.Quantity <= 0) return BadRequest("Quantity must be > 0.");
        _broker.SendOrder(order);
        return CreatedAtAction(nameof(GetById), new { id = order.Id }, order);
    }

    [HttpGet("{id:guid}")]
    public ActionResult<Order> GetById(Guid id)
        => _broker.TryGetOrder(id, out var o) && o is not null ? o : NotFound();

    [HttpGet]
    public ActionResult<IEnumerable<Order>> GetAll()
        => Ok(_broker.GetOrdersSnapshot());

    [HttpDelete("{id:guid}")]
    public IActionResult Cancel(Guid id)
    {
        _broker.CancelOrder(id);
        return NoContent();
    }
}
