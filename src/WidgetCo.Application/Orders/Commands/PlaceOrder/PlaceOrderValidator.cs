using FluentValidation;
using WidgetCo.Application.Common.Models;
using WidgetCo.Domain.Orders;

namespace WidgetCo.Application.Orders.Commands.PlaceOrder;

/// <summary>
/// Structural validation (fast, no I/O). The same limits are enforced again by the Order aggregate:
/// the validator gives the client a clear 400 with ALL problems at once, the domain is the safety net.
/// </summary>
public sealed class PlaceOrderValidator : AbstractValidator<PlaceOrderCommand>
{
    public PlaceOrderValidator()
    {
        RuleFor(c => c.CustomerId).NotEmpty();

        RuleFor(c => c.Items)
            .NotEmpty().WithMessage("An order must have at least one item.")
            .Must(items => items.Count <= Order.MaxLines).WithMessage($"An order can have at most {Order.MaxLines} items.")
            .Must(items => items.Select(i => i.ProductId).Distinct().Count() == items.Count)
            .WithMessage("Each product may appear only once per order; increase the quantity instead.");

        RuleForEach(c => c.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.ProductId).NotEmpty();
            item.RuleFor(i => i.Quantity).InclusiveBetween(OrderLine.MinQuantity, OrderLine.MaxQuantity);
        });

        RuleFor(c => c.ShippingAddress!).SetValidator(new AddressDtoValidator()).When(c => c.ShippingAddress is not null);
    }
}
