using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Orders.Dtos;

namespace WidgetCo.Application.Orders.Commands.ShipOrder;

/// <summary>POST /api/customers/{customerId}/orders/{orderId}/ship (called by the warehouse when the parcel leaves).</summary>
public sealed record ShipOrderCommand(Guid CustomerId, Guid OrderId) : ICommand<ShipmentAccepted>;
