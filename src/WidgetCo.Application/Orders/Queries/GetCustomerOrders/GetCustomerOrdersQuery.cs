using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Common.Models;
using WidgetCo.Application.Orders.Dtos;

namespace WidgetCo.Application.Orders.Queries.GetCustomerOrders;

/// <summary>GET /api/customers/{customerId}/orders. Single-partition query thanks to partition key /customerId.</summary>
public sealed record GetCustomerOrdersQuery(Guid CustomerId, string? ContinuationToken = null, int PageSize = 20)
    : IQuery<TokenPage<OrderSummaryDto>>;
