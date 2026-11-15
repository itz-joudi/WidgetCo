using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Orders.Dtos;

namespace WidgetCo.Application.Orders.Queries.GetOrder;

/// <summary>
/// GET /api/customers/{customerId}/orders/{orderId}. The customer id is in the route on purpose:
/// together with the order id it is a Cosmos POINT READ (id + partition key), the cheapest possible read.
/// </summary>
public sealed record GetOrderQuery(Guid CustomerId, Guid OrderId) : IQuery<OrderDto>;
