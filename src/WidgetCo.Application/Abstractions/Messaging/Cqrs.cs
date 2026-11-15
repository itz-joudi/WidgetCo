using MediatR;

namespace WidgetCo.Application.Abstractions.Messaging;

// CQRS marker interfaces on top of MediatR (mediator pattern).
//
// COMMAND = intent to change state. Returns only an id / acknowledgement, never data to display.
//           Handled with WRITE repositories or the queue port.
// QUERY   = read only, never changes state. Returns DTOs. Handled with READ repositories.
//
// Because every request is either ICommand<T> or IQuery<T>, the split is visible in the type system
// (and in the folder structure: */Commands/* vs */Queries/*).

public interface ICommand<out TResponse> : IRequest<TResponse>
{
}

public interface IQuery<out TResponse> : IRequest<TResponse>
{
}

public interface ICommandHandler<in TCommand, TResponse> : IRequestHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
}

public interface IQueryHandler<in TQuery, TResponse> : IRequestHandler<TQuery, TResponse>
    where TQuery : IQuery<TResponse>
{
}
