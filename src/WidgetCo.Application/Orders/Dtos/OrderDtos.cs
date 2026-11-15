using WidgetCo.Application.Common.Models;
using WidgetCo.Domain.Orders;

namespace WidgetCo.Application.Orders.Dtos;

/// <summary>Response of PlaceOrderCommand: just the ids, so the client can poll the order (202 Accepted + Location).</summary>
public sealed record OrderAccepted(Guid OrderId, Guid CustomerId);

/// <summary>Response of ShipOrderCommand.</summary>
public sealed record ShipmentAccepted(Guid OrderId, Guid CustomerId, DateTimeOffset ShippedDate);

public sealed record OrderDto(
    Guid Id,
    Guid CustomerId,
    string Status,
    DateTimeOffset OrderDate,
    DateTimeOffset? ShippedDate,
    double? ProcessingMinutes,
    AddressDto ShippingAddress,
    IReadOnlyList<OrderLineDto> Lines,
    decimal Total)
{
    public static OrderDto FromDomain(Order order) => new(
        order.Id,
        order.CustomerId,
        order.Status.ToString(),
        order.OrderDate,
        order.ShippedDate,
        order.ProcessingTime is { } t ? Math.Round(t.TotalMinutes, 2) : null,
        AddressDto.FromDomain(order.ShippingAddress),
        order.Lines.Select(l => new OrderLineDto(l.ProductId, l.ProductName, l.UnitPrice, l.Quantity, l.LineTotal)).ToList(),
        order.Total);
}

public sealed record OrderLineDto(Guid ProductId, string ProductName, decimal UnitPrice, int Quantity, decimal LineTotal);

public sealed record OrderSummaryDto(Guid Id, string Status, DateTimeOffset OrderDate, DateTimeOffset? ShippedDate, int LineCount, decimal Total);
