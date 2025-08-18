using Microsoft.AspNetCore.Mvc;
using StockSimulator.Domain;

namespace StockSimulator.Web.Controllers;

[ApiController]
[Route("[controller]")]
public class OrderController : ControllerBase
{
    [HttpPost]
    public void Post(Order order)
    {

    }
}

