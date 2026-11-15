using FluentValidation;
using FluentValidation.Results;
using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Common;
using WidgetCo.Application.Orders.Dtos;
using WidgetCo.Application.Orders.Messages;
using WidgetCo.Application.Ports;
using WidgetCo.Domain.Orders;

namespace WidgetCo.Application.Orders.Commands.PlaceOrder;

/// <summary>
/// The hot path at peak hours. The handler only does cheap work: two lookups and one queue message.
/// The expensive part (writing to Cosmos DB) happens later in the ProcessPlaceOrder Function, at a
/// pace the database can handle (queue-based load leveling). The API can answer 202 in milliseconds.
/// </summary>
public sealed class PlaceOrderHandler(
    IUserDirectory users,
    IProductWriteRepository products,
    IOrderCommandQueue queue,
    TimeProvider time) : ICommandHandler<PlaceOrderCommand, OrderAccepted>
{
    public async Task<OrderAccepted> Handle(PlaceOrderCommand command, CancellationToken cancellationToken)
    {
        // The two lookups hit different stores (Table Storage and SQL), so they run in parallel.
        var productIds = command.Items.Select(i => i.ProductId).ToList();
        var customerTask = users.GetAsync(command.CustomerId, cancellationToken);
        var productsTask = products.GetManyAsync(productIds, cancellationToken);
        await Task.WhenAll(customerTask, productsTask);

        var customer = await customerTask;
        var catalog = (await productsTask).ToDictionary(p => p.Id);

        var failures = new List<ValidationFailure>();
        if (customer is null)
            failures.Add(new ValidationFailure(nameof(command.CustomerId), $"Customer '{command.CustomerId}' does not exist."));

        for (var i = 0; i < command.Items.Count; i++)
        {
            if (!catalog.ContainsKey(command.Items[i].ProductId))
                failures.Add(new ValidationFailure($"Items[{i}].ProductId", $"Product '{command.Items[i].ProductId}' does not exist."));
        }

        if (failures.Count > 0)
            throw new ValidationException(failures);

        // Domain rules: inactive products cannot be ordered, quantity limits, max lines, total >= 0.
        // Name and price are SNAPSHOTTED from the catalog into each line.
        var lines = command.Items.Select(i => catalog[i.ProductId].CreateOrderLine(i.Quantity));
        var address = command.ShippingAddress?.ToDomain() ?? customer!.Address;

        var order = Order.Place(Ids.NewOrderId(), command.CustomerId, address, lines, time.GetUtcNow());

        await queue.EnqueuePlaceOrderAsync(PlaceOrderMessage.FromOrder(order), cancellationToken);

        return new OrderAccepted(order.Id, order.CustomerId);
    }
}
