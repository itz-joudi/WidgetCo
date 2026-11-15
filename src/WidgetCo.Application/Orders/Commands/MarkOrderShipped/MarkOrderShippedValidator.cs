using FluentValidation;
using WidgetCo.Application.Orders.Messages;

namespace WidgetCo.Application.Orders.Commands.MarkOrderShipped;

public sealed class MarkOrderShippedValidator : AbstractValidator<MarkOrderShippedCommand>
{
    public MarkOrderShippedValidator()
    {
        RuleFor(c => c.Message).NotNull().SetValidator(new ShipOrderMessageValidator());
    }

    private sealed class ShipOrderMessageValidator : AbstractValidator<ShipOrderMessage>
    {
        public ShipOrderMessageValidator()
        {
            RuleFor(m => m.MessageVersion).Equal(ShipOrderMessage.CurrentVersion)
                .WithMessage(m => $"Unsupported message version {m.MessageVersion}.");
            RuleFor(m => m.OrderId).NotEmpty();
            RuleFor(m => m.CustomerId).NotEmpty();
        }
    }
}
