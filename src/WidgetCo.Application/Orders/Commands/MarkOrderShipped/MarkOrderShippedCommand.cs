using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Orders.Messages;

namespace WidgetCo.Application.Orders.Commands.MarkOrderShipped;

/// <summary>Sent by the ProcessShipOrder Function for every message on the 'orders-ship' queue.</summary>
public sealed record MarkOrderShippedCommand(ShipOrderMessage Message) : ICommand<MarkOrderShippedResult>;

public enum MarkOrderShippedOutcome
{
    Shipped,

    /// <summary>Same message processed again (at-least-once delivery). Nothing to do.</summary>
    AlreadyShipped,

    /// <summary>A business rule rejects the shipment. Retrying will never help, so the message is completed.</summary>
    Rejected,
}

public sealed record MarkOrderShippedResult(MarkOrderShippedOutcome Outcome, string? Reason = null);
