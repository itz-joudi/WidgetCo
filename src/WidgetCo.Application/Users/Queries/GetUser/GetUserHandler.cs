using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Common.Exceptions;
using WidgetCo.Application.Ports;
using WidgetCo.Application.Users.Dtos;

namespace WidgetCo.Application.Users.Queries.GetUser;

public sealed class GetUserHandler(IUserDirectory users) : IQueryHandler<GetUserQuery, UserDto>
{
    public async Task<UserDto> Handle(GetUserQuery query, CancellationToken cancellationToken)
    {
        var user = await users.GetAsync(query.Id, cancellationToken)
            ?? throw new NotFoundException("User", query.Id);
        return UserDto.FromDomain(user);
    }
}
