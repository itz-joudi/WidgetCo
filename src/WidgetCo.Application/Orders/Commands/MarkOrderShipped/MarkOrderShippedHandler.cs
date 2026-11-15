using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Common.Exceptions;
using WidgetCo.Application.Ports;
using WidgetCo.Domain.Common;

namespace WidgetCo.Application.Orders.Commands.MarkOrderShipped;

/// <summary>
/// Read -> apply domain rule -> conditional replace. Three failure modes, three different reactions:
/// <list type="bullet">
/// <item>Order not found: it may still be waiting in 'orders-place' (two queues, no ordering guarantee).
///       We THROW, so the message is retried later (and goes to the poison queue after 5 attempts).</item>
/// <item>ETag mismatch (someone else changed the order between our read and write): ConcurrencyException
///       bubbles up, the message is retried and the next attempt reads the fresh version.</item>
/// <item>Business rule violation (DomainException): retrying cannot fix it, so we return Rejected
///       and the Function completes the message and logs a warning.</item>
/// </list>
/// </summary>
public sealed class MarkOrderShippedHandler(IOrderWriteRepository orders)
    : ICommandHandler<MarkOrderShippedCommand, MarkOrderShippedResult>
{
    public async Task<MarkOrderShippedResult> Handle(MarkOrderShippedCommand command, CancellationToken cancellationToken)
    {
        var message = command.Message;
        var current = await orders.GetAsync(message.CustomerId, message.OrderId, cancellationToken)
            ?? throw new NotFoundException("Order", message.OrderId);

        bool changed;
        try
        {
            changed = current.Order.MarkShipped(message.ShippedDate);
        }
        catch (DomainException ex)
        {
            return new MarkOrderShippedResult(MarkOrderShippedOutcome.Rejected, ex.Message);
        }

        if (!changed)
            return new MarkOrderShippedResult(MarkOrderShippedOutcome.AlreadyShipped);

        await orders.ReplaceAsync(current.Order, current.ETag, cancellationToken);
        return new MarkOrderShippedResult(MarkOrderShippedOutcome.Shipped);
    }
}
