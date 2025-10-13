using StockSimulator.Domain;

namespace StockSimulator.Database.Repositories;

public interface ITradingRepository
{
    // User/Portfolio operations
    Task<UserAccount?> GetUserAsync(Guid userId);
    Task SaveUserAsync(UserAccount user);
    Task<PortfolioAccount?> GetPortfolioAsync(Guid portfolioId);
    Task<IReadOnlyList<PortfolioAccount>> GetPortfoliosForUserAsync(Guid userId);
    Task<PortfolioAccount?> GetFirstPortfolioAsync();
    Task SavePortfolioAsync(PortfolioAccount portfolio);

    // order operations
    Task<Order?> GetOrderAsync(Guid orderId);
    Task<IReadOnlyList<Order>> GetAllOrdersAsync(Guid? portfolioId = null);
    Task SaveOrderAsync(Order order);
    Task UpdateOrderAsync(Order order);

    // position operations
    Task<Position?> GetPositionAsync(Guid portfolioId, string symbol);
    Task<IReadOnlyList<Position>> GetAllPositionsAsync(Guid? portfolioId = null);
    Task SavePositionAsync(Position position);
    Task UpdatePositionAsync(Position position);

    // execution operations
    Task<IReadOnlyList<Execution>> GetExecutionsAsync(Guid? portfolioId = null);
    Task<IReadOnlyList<Execution>> GetExecutionsForOrderAsync(Guid orderId);
    Task SaveExecutionAsync(Execution execution);

    // portfolio operations
    Task<PortfolioSnapshot?> GetLatestPortfolioSnapshotAsync(Guid portfolioId);
    Task SavePortfolioSnapshotAsync(PortfolioSnapshot snapshot);

    Task<int> SaveChangesAsync();
}

