using FluentValidation;

namespace WidgetCo.Application.Orders.Commands.ShipOrder;

public sealed class ShipOrderValidator : AbstractValidator<ShipOrderCommand>
{
    public ShipOrderValidator()
    {
        RuleFor(c => c.CustomerId).NotEmpty();
        RuleFor(c => c.OrderId).NotEmpty();
    }
}
