using MediatR;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using WidgetCo.Application.Orders.Commands.MarkOrderShipped;
using WidgetCo.Application.Orders.Messages;

namespace WidgetCo.Functions.Functions;

/// <summary>
/// Function 2: drains 'orders-ship' and sets the shipped date on the order (read -> domain rule -> replace
/// with ETag check). The two outcomes that do not need a retry are completed here:
/// - AlreadyShipped: a replay of the same message (at-least-once delivery), harmless;
/// - Rejected: a business rule says no (e.g. shipped twice). Retrying would never help, so we log a warning.
/// Order not found / ETag conflict throw inside the handler, so those messages ARE retried.
/// </summary>
public sealed class ProcessShipOrder(IMediator mediator, ILogger<ProcessShipOrder> logger)
{
    [Function(nameof(ProcessShipOrder))]
    public async Task Run(
        [QueueTrigger(OrderQueues.ShipOrder, Connection = FunctionSettings.QueueConnection)] string message,
        CancellationToken cancellationToken)
    {
        var shipOrder = QueueMessage.Read<ShipOrderMessage>(message);

        var result = await mediator.Send(new MarkOrderShippedCommand(shipOrder), cancellationToken);

        switch (result.Outcome)
        {
            case MarkOrderShippedOutcome.Shipped:
                logger.LogInformation("Order {OrderId} marked as shipped at {ShippedDate:O}", shipOrder.OrderId, shipOrder.ShippedDate);
                break;
            case MarkOrderShippedOutcome.AlreadyShipped:
                logger.LogInformation("Order {OrderId} was already shipped (duplicate delivery), nothing to do", shipOrder.OrderId);
                break;
            case MarkOrderShippedOutcome.Rejected:
                logger.LogWarning("Shipment of order {OrderId} rejected: {Reason}", shipOrder.OrderId, result.Reason);
                break;
        }
    }
}
