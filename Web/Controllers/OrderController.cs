using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using StockSimulator.Core;
using StockSimulator.Domain;
using StockSimulator.Database.Repositories;

namespace StockSimulator.Web.Controllers;

[ApiController]
[Route("[controller]")]
public class OrderController : ControllerBase
{
    private readonly PaperBroker _broker;
    private readonly ITradingRepository _repository;

    public OrderController(PaperBroker broker, ITradingRepository repository)
    {
        _broker = broker;
        _repository = repository;
    }

    [HttpPost]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(Order), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Order>> Post([FromBody] Order order)
    {
        // determine portfolio context (body PortfolioId > header > default)
        Guid portfolioId;
        if (order.PortfolioId != Guid.Empty)
        {
            portfolioId = order.PortfolioId;
        }
        else if (Request.Headers.TryGetValue("X-Portfolio-Id", out var hdr) && Guid.TryParse(hdr, out var pidHdr))
        {
            portfolioId = pidHdr;
        }
        else
        {
            portfolioId = _broker.GetPortfolioIds().FirstOrDefault();
        }

        // create an order with ensured PortfolioId (init-only props)
        var orderToUse = new Order
        {
            PortfolioId = portfolioId,
            Id = order.Id,
            Symbol = order.Symbol,
            Side = order.Side,
            Type = order.Type,
            TimeInForce = order.TimeInForce,
            Quantity = order.Quantity,
            LimitPrice = order.LimitPrice,
            StopPrice = order.StopPrice,
            SubmittedAtUtc = DateTimeOffset.UtcNow
        };
        if (string.IsNullOrWhiteSpace(order.Symbol)) return BadRequest("Symbol is required.");
        if (order.Quantity <= 0) return BadRequest("Quantity must be > 0.");

        // send order to broker (fills it in memory)
        _broker.SendOrder(orderToUse);

        // add small delay to ensure broker processing is complete
        await Task.Delay(100);

        // get the updated order from broker (with fill information)
        if (_broker.TryGetOrder(orderToUse.Id, out var updatedOrder) && updatedOrder != null)
        {
            // save the updated (potentially filled) order to database
            await _repository.SaveOrderAsync(updatedOrder);

            // if order was filled, also save a portfolio snapshot
            if (updatedOrder.Status == OrderStatus.Filled)
            {
                // persist execution as well (so we can rebuild positions if needed)
                var execution = new Execution(updatedOrder.Id, updatedOrder.Symbol, DateTimeOffset.UtcNow,
                    updatedOrder.AvgFillPrice ?? 0m, updatedOrder.FilledQuantity)
                { PortfolioId = updatedOrder.PortfolioId };
                await _repository.SaveExecutionAsync(execution);

                var portfolioSnapshot = new PortfolioSnapshot
                {
                    PortfolioId = updatedOrder.PortfolioId,
                    Id = Guid.NewGuid(),
                    CreatedAtUtc = DateTimeOffset.UtcNow,
                    Cash = _broker.GetPortfolio(updatedOrder.PortfolioId).Cash,
                    Description = $"After filling order {updatedOrder.Id} for {updatedOrder.Symbol}"
                };
                await _repository.SavePortfolioSnapshotAsync(portfolioSnapshot);
            }

            await _repository.SaveChangesAsync();
            orderToUse = updatedOrder; // Return the updated order
        }
        else
        {
            // fallback
            await _repository.SaveOrderAsync(orderToUse);
            await _repository.SaveChangesAsync();
        }

        return CreatedAtAction(nameof(GetById), new { id = orderToUse.Id }, orderToUse);
    }

    [HttpGet("{id:guid}")]
    public ActionResult<Order> GetById(Guid id)
        => _broker.TryGetOrder(id, out var o) && o is not null ? o : NotFound();

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Order>>> GetAll()
    {
        // optional portfolio scoping via header
        Guid? portfolioId = null;
        if (Request.Headers.TryGetValue("X-Portfolio-Id", out var hdr) && Guid.TryParse(hdr, out var pid))
        {
            portfolioId = pid;
        }
        var orders = await _repository.GetAllOrdersAsync(portfolioId);
        return Ok(orders);
    }

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult> Cancel(Guid id)
    {
        if (_broker.TryGetOrder(id, out var order) && order != null)
        {
            var pid = order.PortfolioId;
            _broker.CancelOrder(id, pid);

            // update the order in database
            await _repository.UpdateOrderAsync(order);
            await _repository.SaveChangesAsync();

            return Ok(new { message = "Order cancelled successfully" });
        }

        return NotFound("Order not found");
    }
}

