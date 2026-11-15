using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Ports;

namespace WidgetCo.Application.Orders.Commands.PersistOrder;

/// <summary>
/// IDEMPOTENT by design: Azure Queue Storage delivers at-least-once, so the same message can be processed
/// twice (e.g. the Function crashes after writing but before deleting the message). The order id is chosen
/// by the API and travels in the message, so a second create of the same id is rejected by Cosmos (409)
/// and we simply report "already existed" instead of creating a duplicate order.
/// </summary>
public sealed class PersistOrderHandler(IOrderWriteRepository orders) : ICommandHandler<PersistOrderCommand, PersistOrderResult>
{
    public async Task<PersistOrderResult> Handle(PersistOrderCommand command, CancellationToken cancellationToken)
    {
        var order = command.Message.ToOrder();
        var created = await orders.TryCreateAsync(order, cancellationToken);
        return created ? PersistOrderResult.Created : PersistOrderResult.AlreadyExisted;
    }
}
