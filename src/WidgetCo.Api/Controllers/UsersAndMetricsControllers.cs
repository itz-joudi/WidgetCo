using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using WidgetCo.Api.Contracts;
using WidgetCo.Application.Orders.Queries.GetOrderProcessingMetrics;
using WidgetCo.Application.Users.Commands.RegisterUser;
using WidgetCo.Application.Users.Dtos;
using WidgetCo.Application.Users.Queries.GetUser;

namespace WidgetCo.Api.Controllers;

[ApiController]
[Route("api/users")]
public sealed class UsersController(IMediator mediator) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<CreatedResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register(RegisterUserCommand command, CancellationToken cancellationToken)
    {
        var id = await mediator.Send(command, cancellationToken);
        return CreatedAtRoute(RouteNames.GetUser, new { id }, new CreatedResponse(id));
    }

    [HttpGet("{id:guid}", Name = RouteNames.GetUser)]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetUserQuery(id), cancellationToken));
}

[ApiController]
[Route("api/metrics")]
public sealed class MetricsController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// The "order processed" metric (shippedDate - orderDate) per UTC shipped day, from the CQRS read model.
    /// Example: /api/metrics/order-processing?from=2026-11-01&amp;to=2026-11-15 (max 31 days).
    /// </summary>
    [HttpGet("order-processing")]
    [ProducesResponseType<OrderProcessingMetricsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> OrderProcessing([FromQuery, BindRequired] DateOnly from, [FromQuery, BindRequired] DateOnly to,
        CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetOrderProcessingMetricsQuery(from, to), cancellationToken));
}
