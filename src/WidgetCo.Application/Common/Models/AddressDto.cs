using FluentValidation;
using WidgetCo.Domain.Common;

namespace WidgetCo.Application.Common.Models;

public sealed record AddressDto(string Street, string City, string PostalCode, string Country)
{
    public Address ToDomain() => new(Street, City, PostalCode, Country);

    public static AddressDto FromDomain(Address address)
        => new(address.Street, address.City, address.PostalCode, address.Country);
}

public sealed class AddressDtoValidator : AbstractValidator<AddressDto>
{
    public AddressDtoValidator()
    {
        RuleFor(a => a.Street).NotEmpty().MaximumLength(200);
        RuleFor(a => a.City).NotEmpty().MaximumLength(100);
        RuleFor(a => a.PostalCode).NotEmpty().MaximumLength(20);
        RuleFor(a => a.Country).NotEmpty().Length(2).Matches("^[A-Za-z]{2}$")
            .WithMessage("Country must be a 2-letter ISO 3166 code, e.g. 'NL'.");
    }
}
