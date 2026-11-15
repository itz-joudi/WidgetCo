using WidgetCo.Domain.Common;

namespace WidgetCo.Domain.Users;

/// <summary>
/// A customer profile. Lives in its own store (Table Storage) behind the IUserDirectory boundary,
/// because Wiley and Co shares user info with another department. The shop only references it by id.
/// </summary>
public sealed class UserProfile
{
    private UserProfile(Guid id, string displayName, string email, Address address, DateTimeOffset createdUtc)
    {
        Id = id;
        DisplayName = displayName;
        Email = email;
        Address = address;
        CreatedUtc = createdUtc;
    }

    public Guid Id { get; }
    public string DisplayName { get; }
    public string Email { get; }
    public Address Address { get; }
    public DateTimeOffset CreatedUtc { get; }

    public static UserProfile Create(Guid id, string displayName, string email, Address address, DateTimeOffset createdUtc)
    {
        ArgumentNullException.ThrowIfNull(address);

        var cleanEmail = Guard.Required(email, nameof(Email), 254);
        if (!cleanEmail.Contains('@'))
            throw new DomainException("Email must be a valid e-mail address.");

        return new UserProfile(Guard.NotEmpty(id, nameof(Id)), Guard.Required(displayName, nameof(DisplayName), 100),
            cleanEmail.ToLowerInvariant(), address, createdUtc);
    }
}
