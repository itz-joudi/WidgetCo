using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Common.Exceptions;
using WidgetCo.Application.Orders.Dtos;
using WidgetCo.Application.Ports;

namespace WidgetCo.Application.Orders.Queries.GetOrder;

public sealed class GetOrderHandler(IOrderReadRepository orders) : IQueryHandler<GetOrderQuery, OrderDto>
{
    // Not found can also mean the order is still waiting in the 'orders-place' queue (eventual consistency).
    public async Task<OrderDto> Handle(GetOrderQuery query, CancellationToken cancellationToken)
        => await orders.GetAsync(query.CustomerId, query.OrderId, cancellationToken)
           ?? throw new NotFoundException("Order", query.OrderId);
}
