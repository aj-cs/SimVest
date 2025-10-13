using Microsoft.EntityFrameworkCore;
using StockSimulator.Domain;

namespace StockSimulator.Database.Repositories;

public class TradingRepository : ITradingRepository
{
    private readonly TradingDbContext _context;

    public TradingRepository(TradingDbContext context)
    {
        _context = context;
    }

    // User/Portfolio operations
    public Task<UserAccount?> GetUserAsync(Guid userId)
        => _context.Users.FindAsync(userId).AsTask();

    public Task SaveUserAsync(UserAccount user)
    {
        _context.Users.Add(user);
        return Task.CompletedTask;
    }

    public Task<PortfolioAccount?> GetPortfolioAsync(Guid portfolioId)
        => _context.Portfolios.FindAsync(portfolioId).AsTask();

    public async Task<IReadOnlyList<PortfolioAccount>> GetPortfoliosForUserAsync(Guid userId)
    {
        return await _context.Portfolios.Where(p => p.UserId == userId).ToListAsync();
    }

    public async Task<PortfolioAccount?> GetFirstPortfolioAsync()
    {
        return await _context.Portfolios.FirstOrDefaultAsync();
    }

    public Task SavePortfolioAsync(PortfolioAccount portfolio)
    {
        _context.Portfolios.Add(portfolio);
        return Task.CompletedTask;
    }

    // Order operations
    public async Task<Order?> GetOrderAsync(Guid orderId)
        => await _context.Orders.FindAsync(orderId);

    public async Task<IReadOnlyList<Order>> GetAllOrdersAsync(Guid? portfolioId = null)
    {
        IQueryable<Order> q = _context.Orders;
        if (portfolioId.HasValue)
            q = q.Where(o => o.PortfolioId == portfolioId);
        // sqlite doesn't support DateTimeOffset in ORDER BY, so we fetch all and order in memory
        var orders = await q.ToListAsync();
        return orders.OrderByDescending(o => o.SubmittedAtUtc).ToList();
    }

    public Task SaveOrderAsync(Order order)
    {
        _context.Orders.Add(order);
        return Task.CompletedTask;
    }

    public Task UpdateOrderAsync(Order order)
    {
        _context.Orders.Update(order);
        return Task.CompletedTask;
    }

    // Position operations
    public async Task<Position?> GetPositionAsync(Guid portfolioId, string symbol)
        => await _context.Positions.FindAsync(portfolioId, symbol);

    public async Task<IReadOnlyList<Position>> GetAllPositionsAsync(Guid? portfolioId = null)
    {
        IQueryable<Position> q = _context.Positions;
        if (portfolioId.HasValue)
            q = q.Where(p => p.PortfolioId == portfolioId);
        return await q.ToListAsync();
    }

    public Task SavePositionAsync(Position position)
    {
        _context.Positions.Add(position);
        return Task.CompletedTask;
    }

    public Task UpdatePositionAsync(Position position)
    {
        _context.Positions.Update(position);
        return Task.CompletedTask;
    }

    // Execution operations
    public async Task<IReadOnlyList<Execution>> GetExecutionsAsync(Guid? portfolioId = null)
    {
        IQueryable<Execution> q = _context.Executions;
        if (portfolioId.HasValue)
            q = q.Where(e => e.PortfolioId == portfolioId);
        // same as above sqlite doesnt support DateTimeOffset in order by operations
        var executions = await q.ToListAsync();
        return executions.OrderByDescending(e => e.TimeUtc).ToList();
    }

    public async Task<IReadOnlyList<Execution>> GetExecutionsForOrderAsync(Guid orderId)
    {
        return await _context.Executions.Where(e => e.OrderId == orderId).ToListAsync();
    }

    public Task SaveExecutionAsync(Execution execution)
    {
        _context.Executions.Add(execution);
        return Task.CompletedTask;
    }

    // Portfolio operations
    public async Task<PortfolioSnapshot?> GetLatestPortfolioSnapshotAsync(Guid portfolioId)
    {
        var snapshots = await _context.PortfolioSnapshots.Where(p => p.PortfolioId == portfolioId).ToListAsync();
        return snapshots.OrderByDescending(p => p.CreatedAtUtc).FirstOrDefault();
    }

    public Task SavePortfolioSnapshotAsync(PortfolioSnapshot snapshot)
    {
        _context.PortfolioSnapshots.Add(snapshot);
        return Task.CompletedTask;
    }

    public async Task<int> SaveChangesAsync()
    {
        return await _context.SaveChangesAsync();
    }
}
