using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Common.Models;
using WidgetCo.Application.Orders.Dtos;

namespace WidgetCo.Application.Orders.Commands.PlaceOrder;

/// <summary>
/// POST /api/orders. Note what is NOT in here: prices and product names. Those are looked up
/// server-side in the catalog, a client must never decide what it pays.
/// ShippingAddress is optional; when omitted, the address from the customer's profile is used.
/// </summary>
public sealed record PlaceOrderCommand(Guid CustomerId, IReadOnlyList<PlaceOrderItem> Items, AddressDto? ShippingAddress = null)
    : ICommand<OrderAccepted>;

public sealed record PlaceOrderItem(Guid ProductId, int Quantity);
