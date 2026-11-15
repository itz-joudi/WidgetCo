using FluentValidation;
using WidgetCo.Application.Common.Models;

namespace WidgetCo.Application.Users.Commands.RegisterUser;

public sealed class RegisterUserValidator : AbstractValidator<RegisterUserCommand>
{
    public RegisterUserValidator()
    {
        RuleFor(c => c.DisplayName).NotEmpty().MaximumLength(100);
        RuleFor(c => c.Email).NotEmpty().MaximumLength(254).EmailAddress();
        RuleFor(c => c.Address).NotNull().SetValidator(new AddressDtoValidator());
    }
}
