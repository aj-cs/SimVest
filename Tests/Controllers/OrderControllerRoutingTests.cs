using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using StockSimulator.Core;
using StockSimulator.Database.Repositories;
using StockSimulator.Domain;

namespace StockSimulator.Tests.Controllers;

public class OrderControllerRoutingTests
{
    [Fact]
    public async Task Post_UsesHeaderPortfolioId_WhenBodyMissing()
    {
        // mock PaperBroker and repository
        var repo = new Mock<ITradingRepository>(MockBehavior.Strict);
        repo.Setup(x => x.GetFirstPortfolioAsync()).ReturnsAsync(new PortfolioAccount { Name = "Test", UserId = Guid.NewGuid() });
        repo.Setup(x => x.GetLatestPortfolioSnapshotAsync(It.IsAny<Guid>())).ReturnsAsync((PortfolioSnapshot?)null);
        repo.Setup(x => x.GetAllOrdersAsync(It.IsAny<Guid?>())).ReturnsAsync(Array.Empty<Order>());
        repo.Setup(x => x.SaveOrderAsync(It.IsAny<Order>())).Returns(Task.CompletedTask);
        repo.Setup(x => x.SaveChangesAsync()).ReturnsAsync(1);

        var quotes = new Mock<StockSimulator.Core.Interfaces.IQuoteProvider>(MockBehavior.Strict);
        quotes.Setup(q => q.GetLastPriceAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
              .Returns((string _, CancellationToken __) => Task.FromResult(100m));

        var broker = new PaperBroker(quotes.Object, new BrokerSettings(), () => repo.Object);
        var controller = new StockSimulator.Web.Controllers.OrderController(broker, repo.Object);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };
        var pid = broker.GetPortfolioIds().First();
        controller.HttpContext.Request.Headers["X-Portfolio-Id"] = pid.ToString();

        var order = new Order { Id = Guid.NewGuid(), Symbol = "ABC", Side = OrderSide.Buy, Type = OrderType.Limit, Quantity = 1, LimitPrice = 100m };

        var result = await controller.Post(order);

        // assert
        var created = result.Result as CreatedAtActionResult;
        created.Should().NotBeNull();
        var returnedOrder = created!.Value as Order;
        returnedOrder!.PortfolioId.Should().Be(pid);
    }
}


