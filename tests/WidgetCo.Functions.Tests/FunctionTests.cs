using System.Text.Json;
using MediatR;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using WidgetCo.Application.Common.Exceptions;
using WidgetCo.Application.Common.Models;
using WidgetCo.Application.Orders.Commands.MarkOrderShipped;
using WidgetCo.Application.Orders.Commands.PersistOrder;
using WidgetCo.Application.Orders.Commands.ProjectOrderProcessing;
using WidgetCo.Application.Orders.Messages;
using WidgetCo.Application.Orders.ReadModel;
using WidgetCo.Functions.Functions;
using WidgetCo.Infrastructure.Json;

namespace WidgetCo.Functions.Tests;

/// <summary>
/// The Functions are thin adapters, so the tests check exactly that: the right command, built from the
/// message, is sent to the mediator, and failures propagate (so the queue retries the message).
/// </summary>
public class FunctionTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 15, 13, 0, 0, TimeSpan.Zero);
    private readonly IMediator _mediator = Substitute.For<IMediator>();

    // Serialized EXACTLY like the API's StorageQueueOrderCommandQueue does: this is the contract between the hosts.
    private static string AsQueueMessage<T>(T message) => JsonSerializer.Serialize(message, JsonDefaults.Options);

    private static PlaceOrderMessage PlaceOrder() => new(PlaceOrderMessage.CurrentVersion, Guid.CreateVersion7(), Guid.NewGuid(), Now,
        new AddressDto("Street 1", "Haarlem", "2011AB", "NL"), [new PlaceOrderMessageLine(Guid.NewGuid(), "Widget Pro", 19.95m, 2)]);

    [Fact]
    public async Task ProcessPlaceOrder_sends_PersistOrderCommand_with_the_message_from_the_queue()
    {
        var message = PlaceOrder();
        _mediator.Send(Arg.Any<PersistOrderCommand>(), Arg.Any<CancellationToken>()).Returns(PersistOrderResult.Created);

        await new ProcessPlaceOrder(_mediator, NullLogger<ProcessPlaceOrder>.Instance).Run(AsQueueMessage(message), CancellationToken.None);

        await _mediator.Received(1).Send(
            Arg.Is<PersistOrderCommand>(c => c.Message.OrderId == message.OrderId
                && c.Message.OrderDate == Now
                && c.Message.ShippingAddress == message.ShippingAddress
                && c.Message.Lines.Single().UnitPrice == 19.95m),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessPlaceOrder_treats_a_duplicate_delivery_as_success()
    {
        _mediator.Send(Arg.Any<PersistOrderCommand>(), Arg.Any<CancellationToken>()).Returns(PersistOrderResult.AlreadyExisted);

        await Should.NotThrowAsync(() => new ProcessPlaceOrder(_mediator, NullLogger<ProcessPlaceOrder>.Instance)
            .Run(AsQueueMessage(PlaceOrder()), CancellationToken.None));
    }

    [Fact]
    public async Task ProcessPlaceOrder_lets_failures_bubble_up_so_the_message_is_retried()
    {
        _mediator.Send(Arg.Any<PersistOrderCommand>(), Arg.Any<CancellationToken>()).ThrowsAsync(new TimeoutException("Cosmos unavailable"));

        await Should.ThrowAsync<TimeoutException>(() => new ProcessPlaceOrder(_mediator, NullLogger<ProcessPlaceOrder>.Instance)
            .Run(AsQueueMessage(PlaceOrder()), CancellationToken.None));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    public async Task Unreadable_message_throws_and_ends_up_in_the_poison_queue(string body)
    {
        await Should.ThrowAsync<Exception>(() => new ProcessPlaceOrder(_mediator, NullLogger<ProcessPlaceOrder>.Instance)
            .Run(body, CancellationToken.None));

        await _mediator.DidNotReceiveWithAnyArgs().Send(default(PersistOrderCommand)!, default);
    }

    [Theory]
    [InlineData(MarkOrderShippedOutcome.Shipped)]
    [InlineData(MarkOrderShippedOutcome.AlreadyShipped)]
    [InlineData(MarkOrderShippedOutcome.Rejected)]
    public async Task ProcessShipOrder_completes_the_message_for_every_business_outcome(MarkOrderShippedOutcome outcome)
    {
        var message = new ShipOrderMessage(ShipOrderMessage.CurrentVersion, Guid.NewGuid(), Guid.NewGuid(), Now);
        _mediator.Send(Arg.Any<MarkOrderShippedCommand>(), Arg.Any<CancellationToken>()).Returns(new MarkOrderShippedResult(outcome, "reason"));

        await new ProcessShipOrder(_mediator, NullLogger<ProcessShipOrder>.Instance).Run(AsQueueMessage(message), CancellationToken.None);

        await _mediator.Received(1).Send(
            Arg.Is<MarkOrderShippedCommand>(c => c.Message.OrderId == message.OrderId && c.Message.ShippedDate == Now),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessShipOrder_retries_when_the_order_is_not_stored_yet()
    {
        _mediator.Send(Arg.Any<MarkOrderShippedCommand>(), Arg.Any<CancellationToken>()).ThrowsAsync(new NotFoundException("Order", "x"));

        await Should.ThrowAsync<NotFoundException>(() => new ProcessShipOrder(_mediator, NullLogger<ProcessShipOrder>.Instance)
            .Run(AsQueueMessage(new ShipOrderMessage(1, Guid.NewGuid(), Guid.NewGuid(), Now)), CancellationToken.None));
    }

    [Fact]
    public async Task ProjectOrderProcessing_sends_the_whole_change_feed_batch_to_the_projection()
    {
        IReadOnlyList<OrderChange> changes =
        [
            new(Guid.NewGuid(), Guid.NewGuid(), "Placed", Now, null),
            new(Guid.NewGuid(), Guid.NewGuid(), "Shipped", Now, Now.AddHours(2)),
        ];
        _mediator.Send(Arg.Any<ProjectOrderProcessingCommand>(), Arg.Any<CancellationToken>()).Returns(1);

        await new ProjectOrderProcessing(_mediator, NullLogger<ProjectOrderProcessing>.Instance).Run(changes, CancellationToken.None);

        await _mediator.Received(1).Send(Arg.Is<ProjectOrderProcessingCommand>(c => c.Changes.Count == 2), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Change_feed_document_json_maps_onto_the_OrderChange_contract()
    {
        // Shape of an order document as written by CosmosOrderWriteRepository (camelCase, enum as string, extra fields).
        const string document = """
            { "id": "0193f1c2-0000-7000-8000-000000000001", "customerId": "7f3a0000-0000-4000-8000-000000000002",
              "type": "order", "schemaVersion": 1, "status": "Shipped",
              "orderDate": "2026-11-15T13:00:00+00:00", "shippedDate": "2026-11-16T08:40:00+00:00",
              "shippingAddress": { "street": "s", "city": "c", "postalCode": "p", "country": "NL" },
              "lines": [], "total": 39.90, "_etag": "\"abc\"", "_ts": 1763211600 }
            """;

        var change = JsonSerializer.Deserialize<OrderChange>(document, JsonDefaults.Options)!;

        OrderProcessingEntry.IsShipped(change).ShouldBeTrue();
        change.ShippedDate.ShouldBe(new DateTimeOffset(2026, 11, 16, 8, 40, 0, TimeSpan.Zero));
    }
}
