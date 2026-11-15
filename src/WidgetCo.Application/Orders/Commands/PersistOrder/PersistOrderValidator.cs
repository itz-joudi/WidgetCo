using FluentValidation;
using WidgetCo.Application.Orders.Messages;

namespace WidgetCo.Application.Orders.Commands.PersistOrder;

/// <summary>
/// Guards the consumer against messages it does not understand. A message that fails here is retried
/// and finally lands in 'orders-place-poison' for inspection, instead of creating a broken order.
/// </summary>
public sealed class PersistOrderValidator : AbstractValidator<PersistOrderCommand>
{
    public PersistOrderValidator()
    {
        RuleFor(c => c.Message).NotNull().SetValidator(new PlaceOrderMessageValidator());
    }

    private sealed class PlaceOrderMessageValidator : AbstractValidator<PlaceOrderMessage>
    {
        public PlaceOrderMessageValidator()
        {
            RuleFor(m => m.MessageVersion).Equal(PlaceOrderMessage.CurrentVersion)
                .WithMessage(m => $"Unsupported message version {m.MessageVersion}.");
            RuleFor(m => m.OrderId).NotEmpty();
            RuleFor(m => m.CustomerId).NotEmpty();
            RuleFor(m => m.ShippingAddress).NotNull();
            RuleFor(m => m.Lines).NotEmpty();
        }
    }
}
