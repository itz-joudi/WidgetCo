using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Orders.Messages;

namespace WidgetCo.Application.Orders.Commands.PersistOrder;

/// <summary>Sent by the ProcessPlaceOrder Function for every message on the 'orders-place' queue.</summary>
public sealed record PersistOrderCommand(PlaceOrderMessage Message) : ICommand<PersistOrderResult>;

public enum PersistOrderResult
{
    Created,

    /// <summary>The order was already stored: a duplicate delivery of the same message. Treated as success.</summary>
    AlreadyExisted,
}
