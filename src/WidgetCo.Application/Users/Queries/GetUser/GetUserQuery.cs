using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Users.Dtos;

namespace WidgetCo.Application.Users.Queries.GetUser;

/// <summary>GET /api/users/{id}: a Table Storage point query (PartitionKey + RowKey), the cheapest lookup.</summary>
public sealed record GetUserQuery(Guid Id) : IQuery<UserDto>;
