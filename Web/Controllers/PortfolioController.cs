using Microsoft.AspNetCore.Mvc;
using StockSimulator.Database.Repositories;
using StockSimulator.Domain;
using StockSimulator.Core;

namespace StockSimulator.Web.Controllers;

[ApiController]
[Route("[controller]")]
public class PortfolioController : ControllerBase
{
    private readonly ITradingRepository _repo;
    private readonly PaperBroker _broker;

    public PortfolioController(ITradingRepository repo, PaperBroker broker)
    {
        _repo = repo;
        _broker = broker;
    }

    [HttpPost("users")] // create user
    public async Task<ActionResult<UserAccount>> CreateUser([FromBody] UserAccount user)
    {
        await _repo.SaveUserAsync(user);
        await _repo.SaveChangesAsync();
        return Created($"/users/{user.Id}", user);
    }

    [HttpPost("users/{userId:guid}/portfolios")] // create portfolio for user
    public async Task<ActionResult<PortfolioAccount>> CreatePortfolio(Guid userId, [FromBody] PortfolioAccount portfolio)
    {
        portfolio = new PortfolioAccount { UserId = userId, Name = string.IsNullOrWhiteSpace(portfolio.Name) ? "Portfolio" : portfolio.Name };
        await _repo.SavePortfolioAsync(portfolio);
        await _repo.SaveChangesAsync();
        // Load into broker
        _broker.GetPortfolio(portfolio.Id);
        return Created($"/portfolios/{portfolio.Id}", portfolio);
    }

    [HttpGet("users/{userId:guid}/portfolios")] // list portfolios
    public async Task<ActionResult<IEnumerable<PortfolioAccount>>> GetPortfolios(Guid userId)
    {
        var items = await _repo.GetPortfoliosForUserAsync(userId);
        return Ok(items);
    }

    [HttpGet("{portfolioId:guid}")] // get portfolio summary
    public ActionResult<object> GetPortfolio(Guid portfolioId)
    {
        var p = _broker.GetPortfolio(portfolioId);
        return Ok(new
        {
            portfolioId,
            cash = p.Cash,
            borrowedCash = p.BorrowedCash,
            shortProceeds = p.ShortProceeds,
            positions = p.Positions
        });
    }
}

