using FluentValidation.TestHelper;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using WidgetCo.Application.Common.Exceptions;
using WidgetCo.Application.Orders.Commands.MarkOrderShipped;
using WidgetCo.Application.Orders.Commands.PersistOrder;
using WidgetCo.Application.Orders.Commands.ShipOrder;
using WidgetCo.Application.Orders.Messages;
using WidgetCo.Application.Ports;
using WidgetCo.Domain.Orders;
using static WidgetCo.Application.Tests.TestData;

namespace WidgetCo.Application.Tests.Orders;

public class PersistOrderTests
{
    private readonly IOrderWriteRepository _orders = Substitute.For<IOrderWriteRepository>();

    private static PlaceOrderMessage Message() => PlaceOrderMessage.FromOrder(NewOrder());

    [Fact]
    public async Task New_message_creates_the_order()
    {
        var message = Message();
        _orders.TryCreateAsync(Arg.Any<Order>(), Arg.Any<CancellationToken>()).Returns(true);

        var result = await new PersistOrderHandler(_orders).Handle(new PersistOrderCommand(message), CancellationToken.None);

        result.ShouldBe(PersistOrderResult.Created);
        await _orders.Received(1).TryCreateAsync(
            Arg.Is<Order>(o => o.Id == message.OrderId && o.CustomerId == message.CustomerId && o.OrderDate == message.OrderDate),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Duplicate_delivery_is_treated_as_success()
    {
        _orders.TryCreateAsync(Arg.Any<Order>(), Arg.Any<CancellationToken>()).Returns(false);

        var result = await new PersistOrderHandler(_orders).Handle(new PersistOrderCommand(Message()), CancellationToken.None);

        result.ShouldBe(PersistOrderResult.AlreadyExisted);
    }

    [Fact]
    public void Unknown_message_version_is_rejected()
        => new PersistOrderValidator().TestValidate(new PersistOrderCommand(Message() with { MessageVersion = 99 }))
            .ShouldHaveValidationErrorFor("Message.MessageVersion");
}

public class ShipOrderHandlerTests
{
    private readonly IOrderWriteRepository _orders = Substitute.For<IOrderWriteRepository>();
    private readonly IOrderCommandQueue _queue = Substitute.For<IOrderCommandQueue>();
    private static readonly DateTimeOffset ShipTime = Now.AddHours(20);

    private ShipOrderHandler Handler() => new(_orders, _queue, new FixedTimeProvider(ShipTime));

    [Fact]
    public async Task Enqueues_a_ship_message_stamped_with_the_request_time()
    {
        var order = NewOrder();
        _orders.GetAsync(order.CustomerId, order.Id, Arg.Any<CancellationToken>()).Returns(new VersionedOrder(order, "etag"));

        var result = await Handler().Handle(new ShipOrderCommand(order.CustomerId, order.Id), CancellationToken.None);

        result.ShippedDate.ShouldBe(ShipTime);
        await _queue.Received(1).EnqueueShipOrderAsync(
            Arg.Is<ShipOrderMessage>(m => m.OrderId == order.Id && m.CustomerId == order.CustomerId && m.ShippedDate == ShipTime),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Unknown_order_gives_not_found()
    {
        await Should.ThrowAsync<NotFoundException>(() =>
            Handler().Handle(new ShipOrderCommand(Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None));
    }

    [Fact]
    public async Task Already_shipped_order_gives_conflict_and_nothing_is_enqueued()
    {
        var order = NewOrder();
        order.MarkShipped(Now.AddHours(1));
        _orders.GetAsync(order.CustomerId, order.Id, Arg.Any<CancellationToken>()).Returns(new VersionedOrder(order, "etag"));

        await Should.ThrowAsync<ConflictException>(() =>
            Handler().Handle(new ShipOrderCommand(order.CustomerId, order.Id), CancellationToken.None));

        await _queue.DidNotReceiveWithAnyArgs().EnqueueShipOrderAsync(default!, default);
    }
}

public class MarkOrderShippedHandlerTests
{
    private readonly IOrderWriteRepository _orders = Substitute.For<IOrderWriteRepository>();

    private MarkOrderShippedHandler Handler() => new(_orders);

    private static MarkOrderShippedCommand Command(Order order, DateTimeOffset shippedAt)
        => new(new ShipOrderMessage(ShipOrderMessage.CurrentVersion, order.Id, order.CustomerId, shippedAt));

    private Order StoredOrder(string etag = "etag-1")
    {
        var order = NewOrder();
        _orders.GetAsync(order.CustomerId, order.Id, Arg.Any<CancellationToken>()).Returns(new VersionedOrder(order, etag));
        return order;
    }

    [Fact]
    public async Task Marks_the_order_shipped_and_replaces_it_with_the_etag_that_was_read()
    {
        var order = StoredOrder("etag-1");

        var result = await Handler().Handle(Command(order, Now.AddHours(3)), CancellationToken.None);

        result.Outcome.ShouldBe(MarkOrderShippedOutcome.Shipped);
        await _orders.Received(1).ReplaceAsync(
            Arg.Is<Order>(o => o.Status == OrderStatus.Shipped && o.ShippedDate == Now.AddHours(3)),
            "etag-1",
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Replayed_message_is_ignored_without_writing()
    {
        var order = StoredOrder();
        order.MarkShipped(Now.AddHours(3));

        var result = await Handler().Handle(Command(order, Now.AddHours(3)), CancellationToken.None);

        result.Outcome.ShouldBe(MarkOrderShippedOutcome.AlreadyShipped);
        await _orders.DidNotReceiveWithAnyArgs().ReplaceAsync(default!, default!, default);
    }

    [Fact]
    public async Task Business_rule_violation_is_rejected_instead_of_retried()
    {
        var order = StoredOrder();

        var result = await Handler().Handle(Command(order, Now.AddDays(-1)), CancellationToken.None);

        result.Outcome.ShouldBe(MarkOrderShippedOutcome.Rejected);
        result.Reason.ShouldNotBeNullOrWhiteSpace();
        await _orders.DidNotReceiveWithAnyArgs().ReplaceAsync(default!, default!, default);
    }

    [Fact]
    public async Task Missing_order_throws_so_the_message_is_retried()
    {
        await Should.ThrowAsync<NotFoundException>(() =>
            Handler().Handle(Command(NewOrder(), Now.AddHours(1)), CancellationToken.None));
    }

    [Fact]
    public async Task Concurrency_conflict_bubbles_up_so_the_message_is_retried()
    {
        var order = StoredOrder();
        _orders.ReplaceAsync(Arg.Any<Order>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ConcurrencyException("etag mismatch"));

        await Should.ThrowAsync<ConcurrencyException>(() => Handler().Handle(Command(order, Now.AddHours(1)), CancellationToken.None));
    }
}
