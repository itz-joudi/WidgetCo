using MediatR;
using Microsoft.AspNetCore.Mvc;
using WidgetCo.Api.Contracts;
using WidgetCo.Application.Common.Models;
using WidgetCo.Application.Orders.Commands.PlaceOrder;
using WidgetCo.Application.Orders.Commands.ShipOrder;
using WidgetCo.Application.Orders.Dtos;
using WidgetCo.Application.Orders.Queries.GetCustomerOrders;
using WidgetCo.Application.Orders.Queries.GetOrder;

namespace WidgetCo.Api.Controllers;

// Controllers are THIN on purpose: HTTP in -> command/query -> mediator -> HTTP out. No business logic,
// no data access, no try/catch (errors are mapped centrally by ApiExceptionHandler).

[ApiController]
[Route("api/orders")]
public sealed class OrdersController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Place an order. Answers 202 Accepted (not 201 Created): the order is QUEUED, not yet stored.
    /// The Location header points to where the order will appear once the Function has processed it.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<OrderAccepted>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Place(PlaceOrderCommand command, CancellationToken cancellationToken)
    {
        var accepted = await mediator.Send(command, cancellationToken);
        return AcceptedAtRoute(RouteNames.GetOrder, new { customerId = accepted.CustomerId, orderId = accepted.OrderId }, accepted);
    }
}

[ApiController]
[Route("api/customers/{customerId:guid}/orders")]
public sealed class CustomerOrdersController(IMediator mediator) : ControllerBase
{
    /// <summary>All orders of one customer, newest first (single-partition Cosmos query).</summary>
    [HttpGet]
    [ProducesResponseType<TokenPage<OrderSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(Guid customerId, [FromQuery] string? continuationToken, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
        => Ok(await mediator.Send(new GetCustomerOrdersQuery(customerId, continuationToken, pageSize), cancellationToken));

    /// <summary>One order (Cosmos point read). 404 can also mean "still in the queue", try again shortly.</summary>
    [HttpGet("{orderId:guid}", Name = RouteNames.GetOrder)]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid customerId, Guid orderId, CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetOrderQuery(customerId, orderId), cancellationToken));

    /// <summary>Mark an order as shipped (called by the warehouse). Queued as well, so 202.</summary>
    [HttpPost("{orderId:guid}/ship")]
    [ProducesResponseType<ShipmentAccepted>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Ship(Guid customerId, Guid orderId, CancellationToken cancellationToken)
    {
        var accepted = await mediator.Send(new ShipOrderCommand(customerId, orderId), cancellationToken);
        return AcceptedAtRoute(RouteNames.GetOrder, new { customerId, orderId }, accepted);
    }
}
