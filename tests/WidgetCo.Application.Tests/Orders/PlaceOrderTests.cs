using FluentValidation;
using FluentValidation.TestHelper;
using NSubstitute;
using Shouldly;
using WidgetCo.Application.Orders.Commands.PlaceOrder;
using WidgetCo.Application.Orders.Messages;
using WidgetCo.Application.Ports;
using WidgetCo.Domain.Common;
using WidgetCo.Domain.Products;
using static WidgetCo.Application.Tests.TestData;

namespace WidgetCo.Application.Tests.Orders;

public class PlaceOrderHandlerTests
{
    private readonly IUserDirectory _users = Substitute.For<IUserDirectory>();
    private readonly IProductWriteRepository _products = Substitute.For<IProductWriteRepository>();
    private readonly IOrderCommandQueue _queue = Substitute.For<IOrderCommandQueue>();
    private readonly PlaceOrderHandler _handler;
    private PlaceOrderMessage? _sent;

    public PlaceOrderHandlerTests()
    {
        _handler = new PlaceOrderHandler(_users, _products, _queue, new FixedTimeProvider(Now));
        _queue.EnqueuePlaceOrderAsync(Arg.Do<PlaceOrderMessage>(m => _sent = m), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
    }

    private void Given(Guid customerId, params Product[] products)
    {
        _users.GetAsync(customerId, Arg.Any<CancellationToken>()).Returns(NewUser(customerId));
        _products.GetManyAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(products.ToList());
    }

    [Fact]
    public async Task Enqueues_the_order_with_prices_looked_up_server_side()
    {
        var customerId = Guid.NewGuid();
        var widget = NewProduct(price: 19.95m);
        Given(customerId, widget);

        var result = await _handler.Handle(new PlaceOrderCommand(customerId, [new PlaceOrderItem(widget.Id, 2)]), CancellationToken.None);

        _sent.ShouldNotBeNull();
        _sent.OrderId.ShouldBe(result.OrderId);
        _sent.MessageVersion.ShouldBe(PlaceOrderMessage.CurrentVersion);
        var line = _sent.Lines.ShouldHaveSingleItem();
        line.UnitPrice.ShouldBe(19.95m);
        line.ProductName.ShouldBe("Widget Pro");
        line.Quantity.ShouldBe(2);
    }

    [Fact]
    public async Task Order_date_is_stamped_at_request_time_not_at_processing_time()
    {
        var customerId = Guid.NewGuid();
        var widget = NewProduct();
        Given(customerId, widget);

        await _handler.Handle(new PlaceOrderCommand(customerId, [new PlaceOrderItem(widget.Id, 1)]), CancellationToken.None);

        _sent!.OrderDate.ShouldBe(Now);
    }

    [Fact]
    public async Task Uses_the_profile_address_as_snapshot_when_none_is_given()
    {
        var customerId = Guid.NewGuid();
        var widget = NewProduct();
        Given(customerId, widget);

        await _handler.Handle(new PlaceOrderCommand(customerId, [new PlaceOrderItem(widget.Id, 1)]), CancellationToken.None);

        _sent!.ShippingAddress.City.ShouldBe("Haarlem");
    }

    [Fact]
    public async Task Uses_the_given_shipping_address_when_provided()
    {
        var customerId = Guid.NewGuid();
        var widget = NewProduct();
        Given(customerId, widget);

        await _handler.Handle(new PlaceOrderCommand(customerId, [new PlaceOrderItem(widget.Id, 1)], AddressDto("Amsterdam")),
            CancellationToken.None);

        _sent!.ShippingAddress.City.ShouldBe("Amsterdam");
    }

    [Fact]
    public async Task Unknown_customer_and_unknown_product_are_reported_together()
    {
        _users.GetAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Domain.Users.UserProfile?)null);
        _products.GetManyAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(new List<Product>());

        var ex = await Should.ThrowAsync<ValidationException>(() =>
            _handler.Handle(new PlaceOrderCommand(Guid.NewGuid(), [new PlaceOrderItem(Guid.NewGuid(), 1)]), CancellationToken.None));

        ex.Errors.Select(e => e.PropertyName).ShouldBe(["CustomerId", "Items[0].ProductId"], ignoreOrder: true);
        await _queue.DidNotReceiveWithAnyArgs().EnqueuePlaceOrderAsync(default!, default);
    }

    [Fact]
    public async Task Inactive_product_cannot_be_ordered_and_nothing_is_enqueued()
    {
        var customerId = Guid.NewGuid();
        var discontinued = NewProduct(active: false);
        Given(customerId, discontinued);

        await Should.ThrowAsync<DomainException>(() =>
            _handler.Handle(new PlaceOrderCommand(customerId, [new PlaceOrderItem(discontinued.Id, 1)]), CancellationToken.None));

        await _queue.DidNotReceiveWithAnyArgs().EnqueuePlaceOrderAsync(default!, default);
    }
}

public class PlaceOrderValidatorTests
{
    private readonly PlaceOrderValidator _validator = new();

    private static PlaceOrderCommand Valid() => new(Guid.NewGuid(), [new PlaceOrderItem(Guid.NewGuid(), 1)]);

    [Fact]
    public void Valid_command_passes() => _validator.TestValidate(Valid()).ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Empty_order_fails() => _validator.TestValidate(Valid() with { Items = [] }).ShouldHaveValidationErrorFor(c => c.Items);

    [Fact]
    public void More_than_20_items_fails()
    {
        var items = Enumerable.Range(0, 21).Select(_ => new PlaceOrderItem(Guid.NewGuid(), 1)).ToList();
        _validator.TestValidate(Valid() with { Items = items }).ShouldHaveValidationErrorFor(c => c.Items);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void Quantity_out_of_range_fails(int quantity)
        => _validator.TestValidate(Valid() with { Items = [new PlaceOrderItem(Guid.NewGuid(), quantity)] })
            .ShouldHaveValidationErrorFor("Items[0].Quantity");

    [Fact]
    public void Duplicate_products_fail()
    {
        var id = Guid.NewGuid();
        _validator.TestValidate(Valid() with { Items = [new PlaceOrderItem(id, 1), new PlaceOrderItem(id, 2)] })
            .ShouldHaveValidationErrorFor(c => c.Items);
    }

    [Fact]
    public void Invalid_shipping_address_fails()
        => _validator.TestValidate(Valid() with { ShippingAddress = AddressDto() with { Country = "Netherlands" } })
            .ShouldHaveValidationErrorFor("ShippingAddress.Country");
}
