using FluentValidation;

namespace WidgetCo.Application.Orders.Queries.GetOrder;

public sealed class GetOrderValidator : AbstractValidator<GetOrderQuery>
{
    public GetOrderValidator()
    {
        RuleFor(q => q.CustomerId).NotEmpty();
        RuleFor(q => q.OrderId).NotEmpty();
    }
}
