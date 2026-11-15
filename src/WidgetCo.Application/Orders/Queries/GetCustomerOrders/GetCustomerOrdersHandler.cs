using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Common.Models;
using WidgetCo.Application.Orders.Dtos;
using WidgetCo.Application.Ports;

namespace WidgetCo.Application.Orders.Queries.GetCustomerOrders;

public sealed class GetCustomerOrdersHandler(IOrderReadRepository orders)
    : IQueryHandler<GetCustomerOrdersQuery, TokenPage<OrderSummaryDto>>
{
    public Task<TokenPage<OrderSummaryDto>> Handle(GetCustomerOrdersQuery query, CancellationToken cancellationToken)
        => orders.ListByCustomerAsync(query.CustomerId, query.ContinuationToken, query.PageSize, cancellationToken);
}
