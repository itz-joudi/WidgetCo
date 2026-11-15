using MediatR;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using WidgetCo.Application.Orders.Commands.PersistOrder;
using WidgetCo.Application.Orders.Messages;

namespace WidgetCo.Functions.Functions;

/// <summary>
/// Function 1 (CQRS write side, queue-based load leveling): drains 'orders-place' and stores each order in
/// Cosmos DB. At peak hours orders pile up in the queue instead of hammering the database; this Function
/// processes them at the rate set in host.json (batchSize / newBatchThreshold) times the number of instances.
///
/// THIN on purpose: deserialize -> mediator -> log. All rules live in the Application/Domain layers.
/// Failure handling: any exception = message becomes visible again and is retried; after maxDequeueCount (5)
/// attempts the host moves it to 'orders-place-poison'.
/// </summary>
public sealed class ProcessPlaceOrder(IMediator mediator, ILogger<ProcessPlaceOrder> logger)
{
    [Function(nameof(ProcessPlaceOrder))]
    public async Task Run(
        [QueueTrigger(OrderQueues.PlaceOrder, Connection = FunctionSettings.QueueConnection)] string message,
        CancellationToken cancellationToken)
    {
        var placeOrder = QueueMessage.Read<PlaceOrderMessage>(message);

        var result = await mediator.Send(new PersistOrderCommand(placeOrder), cancellationToken);

        if (result == PersistOrderResult.AlreadyExisted)
            logger.LogInformation("Order {OrderId} was already stored (duplicate delivery), nothing to do", placeOrder.OrderId);
        else
            logger.LogInformation("Order {OrderId} for customer {CustomerId} stored", placeOrder.OrderId, placeOrder.CustomerId);
    }
}
