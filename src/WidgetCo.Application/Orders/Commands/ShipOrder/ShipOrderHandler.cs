using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Common.Exceptions;
using WidgetCo.Application.Orders.Dtos;
using WidgetCo.Application.Orders.Messages;
using WidgetCo.Application.Ports;
using WidgetCo.Domain.Orders;

namespace WidgetCo.Application.Orders.Commands.ShipOrder;

/// <summary>
/// Does one cheap point read (about 1 RU) before enqueueing, so the caller gets an immediate 404 / 409
/// instead of a message that can never succeed. The actual update happens in the ProcessShipOrder Function.
/// The shipped date is stamped HERE (request time), see <see cref="ShipOrderMessage"/>.
/// </summary>
public sealed class ShipOrderHandler(IOrderWriteRepository orders, IOrderCommandQueue queue, TimeProvider time)
    : ICommandHandler<ShipOrderCommand, ShipmentAccepted>
{
    public async Task<ShipmentAccepted> Handle(ShipOrderCommand command, CancellationToken cancellationToken)
    {
        // Not found can also mean "still in the orders-place queue" (eventual consistency); the client may retry.
        var current = await orders.GetAsync(command.CustomerId, command.OrderId, cancellationToken)
            ?? throw new NotFoundException("Order", command.OrderId);

        if (current.Order.Status == OrderStatus.Shipped)
            throw new ConflictException($"Order '{command.OrderId}' has already been shipped.");

        var shippedDate = time.GetUtcNow();
        await queue.EnqueueShipOrderAsync(
            new ShipOrderMessage(ShipOrderMessage.CurrentVersion, command.OrderId, command.CustomerId, shippedDate),
            cancellationToken);

        return new ShipmentAccepted(command.OrderId, command.CustomerId, shippedDate);
    }
}
