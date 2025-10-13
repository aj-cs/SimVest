using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Moq;
using StockSimulator.Core;
using StockSimulator.Database.Repositories;
using StockSimulator.Domain;

namespace StockSimulator.Tests.Controllers;

public class PortfolioControllerTests
{
    [Fact]
    public async Task CreateUser_And_CreatePortfolio_Then_List()
    {
        // arrange
        var repo = new Mock<ITradingRepository>(MockBehavior.Strict);
        var quotes = new Mock<StockSimulator.Core.Interfaces.IQuoteProvider>(MockBehavior.Strict);
        quotes.Setup(q => q.GetLastPriceAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
              .Returns((string _, CancellationToken __) => Task.FromResult(100m));

        // repo behaviors
        repo.Setup(x => x.SaveUserAsync(It.IsAny<UserAccount>())).Returns(Task.CompletedTask);
        repo.Setup(x => x.SavePortfolioAsync(It.IsAny<PortfolioAccount>())).Returns(Task.CompletedTask);
        repo.Setup(x => x.SaveChangesAsync()).ReturnsAsync(1);
        repo.Setup(x => x.GetFirstPortfolioAsync()).ReturnsAsync((PortfolioAccount?)null);
        repo.Setup(x => x.GetLatestPortfolioSnapshotAsync(It.IsAny<Guid>()))
            .ReturnsAsync((PortfolioSnapshot?)null);
        repo.Setup(x => x.GetAllOrdersAsync(It.IsAny<Guid?>()))
            .ReturnsAsync(Array.Empty<Order>());
        repo.Setup(x => x.GetPortfoliosForUserAsync(It.IsAny<Guid>()))
            .ReturnsAsync(new List<PortfolioAccount>());

        var broker = new PaperBroker(quotes.Object, new BrokerSettings(), () => repo.Object);
        var controller = new StockSimulator.Web.Controllers.PortfolioController(repo.Object, broker);

        // create user
        var user = new UserAccount { Email = "test@example.com" };
        var createUserResult = await controller.CreateUser(user);
        createUserResult.Result.Should().BeOfType<CreatedResult>();

        // create portfolio for user
        var createPortfolioResult = await controller.CreatePortfolio(user.Id, new PortfolioAccount { Name = "P1" });
        createPortfolioResult.Result.Should().BeOfType<CreatedResult>();
        var createdPortfolio = ((CreatedResult)createPortfolioResult.Result!).Value as PortfolioAccount;
        createdPortfolio.Should().NotBeNull();

        // : list portfolios
        repo.Setup(x => x.GetPortfoliosForUserAsync(user.Id))
            .ReturnsAsync(new List<PortfolioAccount> { createdPortfolio! });
        var listResult = await controller.GetPortfolios(user.Id);
        var ok = listResult.Result as OkObjectResult;
        ok.Should().NotBeNull();
        var list = ok!.Value as IEnumerable<PortfolioAccount>;
        list.Should().NotBeNull();
        list!.Select(p => p.Id).Should().Contain(createdPortfolio!.Id);
    }

    [Fact]
    public void GetPortfolio_ReturnsSummary_ForExistingId()
    {
        var repo = new Mock<ITradingRepository>(MockBehavior.Strict);
        var quotes = new Mock<StockSimulator.Core.Interfaces.IQuoteProvider>(MockBehavior.Strict);
        quotes.Setup(q => q.GetLastPriceAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
              .Returns((string _, CancellationToken __) => Task.FromResult(100m));

        // seed first portfolio for broker
        repo.Setup(x => x.GetFirstPortfolioAsync()).ReturnsAsync(new PortfolioAccount { UserId = Guid.NewGuid(), Name = "Default" });
        repo.Setup(x => x.GetLatestPortfolioSnapshotAsync(It.IsAny<Guid>()))
            .ReturnsAsync((PortfolioSnapshot?)null);
        repo.Setup(x => x.GetAllOrdersAsync(It.IsAny<Guid?>()))
            .ReturnsAsync(Array.Empty<Order>());

        var broker = new PaperBroker(quotes.Object, new BrokerSettings(), () => repo.Object);
        var pid = broker.GetPortfolioIds().First();
        var controller = new StockSimulator.Web.Controllers.PortfolioController(repo.Object, broker);

        var result = controller.GetPortfolio(pid);
        var ok = result.Result as OkObjectResult;
        ok.Should().NotBeNull();
        var payload = ok!.Value!;
        var type = payload.GetType();
        var idProp = type.GetProperty("portfolioId");
        idProp.Should().NotBeNull();
        var idVal = (Guid)idProp!.GetValue(payload)!;
        idVal.Should().Be(pid);
    }
}


