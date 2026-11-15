using FluentValidation;
using WidgetCo.Application.Common.Models;
using WidgetCo.Application.Orders.Dtos;

namespace WidgetCo.Application.Orders.Queries.GetCustomerOrders;

public sealed class GetCustomerOrdersValidator : AbstractValidator<GetCustomerOrdersQuery>
{
    public GetCustomerOrdersValidator()
    {
        RuleFor(q => q.CustomerId).NotEmpty();
        RuleFor(q => q.PageSize).InclusiveBetween(1, TokenPage<OrderSummaryDto>.MaxPageSize);
    }
}
