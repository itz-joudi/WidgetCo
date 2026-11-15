using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Common.Models;

namespace WidgetCo.Application.Users.Commands.RegisterUser;

/// <summary>POST /api/users. Returns the new user id.</summary>
public sealed record RegisterUserCommand(string DisplayName, string Email, AddressDto Address) : ICommand<Guid>;
