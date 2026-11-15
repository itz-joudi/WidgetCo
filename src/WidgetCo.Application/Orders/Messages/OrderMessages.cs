using WidgetCo.Application.Common.Models;
using WidgetCo.Domain.Orders;

namespace WidgetCo.Application.Orders.Messages;

// Queue message CONTRACTS shared by the Api (producer) and the Functions (consumer).
// The Api and Functions never reference each other; this file is the only thing they share.
//
// - MessageVersion lets us evolve the contract while old messages are still in the queue.
// - Messages are small (max 20 lines, roughly 3 KB) and stay far below the 64 KB Queue Storage limit.
// - OrderDate / ShippedDate are stamped by the API when the request is made, NOT when the Function
//   processes the message. Otherwise a long queue at peak hours would distort the "order processed"
//   metric (we would be measuring our own queue instead of the warehouse).

public static class OrderQueues
{
    public const string PlaceOrder = "orders-place";
    public const string ShipOrder = "orders-ship";
}

public sealed record PlaceOrderMessage(
    int MessageVersion,
    Guid OrderId,
    Guid CustomerId,
    DateTimeOffset OrderDate,
    AddressDto ShippingAddress,
    IReadOnlyList<PlaceOrderMessageLine> Lines)
{
    public const int CurrentVersion = 1;

    public static PlaceOrderMessage FromOrder(Order order) => new(
        CurrentVersion,
        order.Id,
        order.CustomerId,
        order.OrderDate,
        AddressDto.FromDomain(order.ShippingAddress),
        order.Lines.Select(l => new PlaceOrderMessageLine(l.ProductId, l.ProductName, l.UnitPrice, l.Quantity)).ToList());

    /// <summary>Rebuilds the domain order; all order rules are enforced again on the consumer side.</summary>
    public Order ToOrder() => Order.Place(
        OrderId,
        CustomerId,
        ShippingAddress.ToDomain(),
        Lines.Select(l => new OrderLine(l.ProductId, l.ProductName, l.UnitPrice, l.Quantity)),
        OrderDate);
}

public sealed record PlaceOrderMessageLine(Guid ProductId, string ProductName, decimal UnitPrice, int Quantity);

public sealed record ShipOrderMessage(int MessageVersion, Guid OrderId, Guid CustomerId, DateTimeOffset ShippedDate)
{
    public const int CurrentVersion = 1;
}
