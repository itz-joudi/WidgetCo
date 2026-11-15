using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Common;
using WidgetCo.Application.Ports;
using WidgetCo.Domain.Users;

namespace WidgetCo.Application.Users.Commands.RegisterUser;

/// <summary>
/// Trade-off (documented in DATA-DESIGN.md): with PartitionKey = userId, Table Storage cannot cheaply check
/// whether an e-mail address is already taken. A production version would add an "email index" row
/// (PartitionKey = normalised e-mail) written in the same partition-scoped way. Out of scope for the PoC.
/// </summary>
public sealed class RegisterUserHandler(IUserDirectory users, TimeProvider time) : ICommandHandler<RegisterUserCommand, Guid>
{
    public async Task<Guid> Handle(RegisterUserCommand command, CancellationToken cancellationToken)
    {
        var user = UserProfile.Create(Ids.NewUserId(), command.DisplayName, command.Email,
            command.Address.ToDomain(), time.GetUtcNow());

        await users.CreateAsync(user, cancellationToken);
        return user.Id;
    }
}
