using WidgetCo.Application.Common.Models;
using WidgetCo.Domain.Users;

namespace WidgetCo.Application.Users.Dtos;

public sealed record UserDto(Guid Id, string DisplayName, string Email, AddressDto Address, DateTimeOffset CreatedUtc)
{
    public static UserDto FromDomain(UserProfile user)
        => new(user.Id, user.DisplayName, user.Email, AddressDto.FromDomain(user.Address), user.CreatedUtc);
}
