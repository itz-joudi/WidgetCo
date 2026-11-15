using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using WidgetCo.Application.Common.Models;
using WidgetCo.Application.Orders.Messages;
using WidgetCo.Application.Orders.ReadModel;
using WidgetCo.Application.Ports;
using WidgetCo.Domain.Orders;
using WidgetCo.Domain.Products;
using WidgetCo.Domain.Users;

namespace WidgetCo.Api.Tests;

public sealed class OrdersApiTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public OrdersApiTests() => _client = _factory.CreateClient();

    public void Dispose() => _factory.Dispose();

    private (UserProfile User, Product Product) GivenCustomerAndProduct(bool active = true)
    {
        var user = UserProfile.Create(Guid.NewGuid(), "Jan", "jan@example.com", new("Street 1", "Haarlem", "2011AB", "NL"), ApiFactory.Now);
        var product = Product.Create(Guid.NewGuid(), 1, "Widget Pro", null, null, 19.95m);
        if (!active) product.Update(product.Name, null, null, product.Price, isActive: false);

        _factory.Users.GetAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _factory.ProductsWrite.GetManyAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([product]);
        return (user, product);
    }

    [Fact]
    public async Task Placing_an_order_returns_202_with_a_location_and_puts_a_message_on_the_queue()
    {
        var (user, product) = GivenCustomerAndProduct();

        var response = await _client.PostAsJsonAsync("/api/orders",
            new { customerId = user.Id, items = new[] { new { productId = product.Id, quantity = 2 } } });

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var orderId = body.GetProperty("orderId").GetGuid();
        response.Headers.Location!.AbsolutePath.ShouldBe($"/api/customers/{user.Id}/orders/{orderId}");
        await _factory.Queue.Received(1).EnqueuePlaceOrderAsync(
            Arg.Is<PlaceOrderMessage>(m => m.OrderId == orderId && m.Lines[0].UnitPrice == 19.95m), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Invalid_order_returns_400_problem_details_with_camelCase_field_names()
    {
        var response = await _client.PostAsJsonAsync("/api/orders",
            new { customerId = Guid.NewGuid(), items = new[] { new { productId = Guid.NewGuid(), quantity = 0 } } });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("errors").TryGetProperty("items[0].quantity", out _).ShouldBeTrue();
        await _factory.Queue.DidNotReceiveWithAnyArgs().EnqueuePlaceOrderAsync(default!, default);
    }

    [Fact]
    public async Task Ordering_an_inactive_product_returns_422()
    {
        var (user, product) = GivenCustomerAndProduct(active: false);

        var response = await _client.PostAsJsonAsync("/api/orders",
            new { customerId = user.Id, items = new[] { new { productId = product.Id, quantity = 1 } } });

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Unknown_order_returns_404_problem_details()
    {
        var response = await _client.GetAsync($"/api/customers/{Guid.NewGuid()}/orders/{Guid.NewGuid()}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Shipping_an_already_shipped_order_returns_409()
    {
        var order = Order.Place(Guid.CreateVersion7(), Guid.NewGuid(), new("Street 1", "Haarlem", "2011AB", "NL"),
            [new OrderLine(Guid.NewGuid(), "Widget", 10m, 1)], ApiFactory.Now.AddHours(-2));
        order.MarkShipped(ApiFactory.Now.AddHours(-1));
        _factory.OrdersWrite.GetAsync(order.CustomerId, order.Id, Arg.Any<CancellationToken>()).Returns(new VersionedOrder(order, "etag"));

        var response = await _client.PostAsync($"/api/customers/{order.CustomerId}/orders/{order.Id}/ship", null);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Shipping_returns_202_and_enqueues_a_ship_message()
    {
        var order = Order.Place(Guid.CreateVersion7(), Guid.NewGuid(), new("Street 1", "Haarlem", "2011AB", "NL"),
            [new OrderLine(Guid.NewGuid(), "Widget", 10m, 1)], ApiFactory.Now.AddHours(-2));
        _factory.OrdersWrite.GetAsync(order.CustomerId, order.Id, Arg.Any<CancellationToken>()).Returns(new VersionedOrder(order, "etag"));

        var response = await _client.PostAsync($"/api/customers/{order.CustomerId}/orders/{order.Id}/ship", null);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await _factory.Queue.Received(1).EnqueueShipOrderAsync(
            Arg.Is<ShipOrderMessage>(m => m.OrderId == order.Id && m.ShippedDate == ApiFactory.Now), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Metrics_endpoint_returns_one_entry_per_day()
    {
        _factory.Metrics.GetDailyStatsAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(ci => new DailyProcessingStats(ci.Arg<DateOnly>(), 2, 30, 20, 40));

        var response = await _client.GetAsync("/api/metrics/order-processing?from=2026-11-01&to=2026-11-03");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("days").GetArrayLength().ShouldBe(3);
        body.GetProperty("totalOrders").GetInt32().ShouldBe(6);
    }

    [Fact]
    public async Task Metrics_without_dates_returns_400()
    {
        var response = await _client.GetAsync("/api/metrics/order-processing");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Customer_order_list_passes_the_continuation_token_through()
    {
        var customerId = Guid.NewGuid();
        _factory.OrdersRead.ListByCustomerAsync(customerId, "abc", 5, Arg.Any<CancellationToken>())
            .Returns(new TokenPage<Application.Orders.Dtos.OrderSummaryDto>([], "next"));

        var response = await _client.GetAsync($"/api/customers/{customerId}/orders?continuationToken=abc&pageSize=5");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("continuationToken").GetString().ShouldBe("next");
    }

    [Fact]
    public async Task Unexpected_errors_return_500_without_internal_details()
    {
        _factory.Users.GetAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("secret connection string"));

        var response = await _client.GetAsync($"/api/users/{Guid.NewGuid()}");

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("secret");
    }
}
