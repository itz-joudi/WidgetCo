namespace WidgetCo.Domain.Common;

/// <summary>
/// Value object: two addresses with the same fields are the same address (record equality).
/// Used by the user profile AND copied into every order as a snapshot, because an order must keep
/// the address it was shipped to even if the customer moves later (deliberate denormalisation).
/// </summary>
public sealed record Address
{
    public Address(string street, string city, string postalCode, string country)
    {
        Street = Guard.Required(street, nameof(Street), 200);
        City = Guard.Required(city, nameof(City), 100);
        PostalCode = Guard.Required(postalCode, nameof(PostalCode), 20);

        var c = Guard.Required(country, nameof(Country), 2).ToUpperInvariant();
        if (c.Length != 2 || !c.All(char.IsAsciiLetter))
            throw new DomainException("Country must be a 2-letter ISO 3166 code, e.g. 'NL'.");
        Country = c;
    }

    public string Street { get; }
    public string City { get; }
    public string PostalCode { get; }
    public string Country { get; }
}
