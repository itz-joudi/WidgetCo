using System.Globalization;
using WidgetCo.Application.Common.Models;
using WidgetCo.Application.Orders.Dtos;
using WidgetCo.Application.Orders.ReadModel;
using WidgetCo.Domain.Common;
using WidgetCo.Domain.Orders;
using WidgetCo.Domain.Reviews;

namespace WidgetCo.Infrastructure.Cosmos;

// Storage schema (what the JSON in Cosmos looks like). Kept separate from domain classes and API DTOs, so
// the document format can evolve on its own. Serialized with camelCase, so "Id" becomes the required "id".
// All dates are stored in UTC: ISO-8601 strings with the same offset sort correctly (ORDER BY orderDate).

/// <summary>
/// One document per order. Lines and shipping address are EMBEDDED: they are always read together with the
/// order, never on their own, and bounded in size (max 20 lines), so embedding means one read instead of joins.
/// Product name and price are snapshots (denormalised on purpose).
/// </summary>
internal sealed record OrderDocument(
    Guid Id,
    Guid CustomerId,
    string Type,
    int SchemaVersion,
    OrderStatus Status,
    DateTimeOffset OrderDate,
    DateTimeOffset? ShippedDate,
    AddressDocument ShippingAddress,
    IReadOnlyList<OrderLineDocument> Lines,
    decimal Total)
{
    public const string DocumentType = "order";

    public static OrderDocument FromDomain(Order o) => new(
        o.Id, o.CustomerId, DocumentType, 1, o.Status,
        o.OrderDate.ToUniversalTime(), o.ShippedDate?.ToUniversalTime(),
        new AddressDocument(o.ShippingAddress.Street, o.ShippingAddress.City, o.ShippingAddress.PostalCode, o.ShippingAddress.Country),
        o.Lines.Select(l => new OrderLineDocument(l.ProductId, l.ProductName, l.UnitPrice, l.Quantity)).ToList(),
        o.Total);

    public Order ToDomain() => Order.Rehydrate(
        Id, CustomerId,
        new Address(ShippingAddress.Street, ShippingAddress.City, ShippingAddress.PostalCode, ShippingAddress.Country),
        Lines.Select(l => new OrderLine(l.ProductId, l.ProductName, l.UnitPrice, l.Quantity)),
        OrderDate, Status, ShippedDate);

    public OrderDto ToDto() => new(
        Id, CustomerId, Status.ToString(), OrderDate, ShippedDate,
        ShippedDate is { } s ? Math.Round((s - OrderDate).TotalMinutes, 2) : null,
        new AddressDto(ShippingAddress.Street, ShippingAddress.City, ShippingAddress.PostalCode, ShippingAddress.Country),
        Lines.Select(l => new OrderLineDto(l.ProductId, l.ProductName, l.UnitPrice, l.Quantity, l.UnitPrice * l.Quantity)).ToList(),
        Total);
}

internal sealed record AddressDocument(string Street, string City, string PostalCode, string Country);

internal sealed record OrderLineDocument(Guid ProductId, string ProductName, decimal UnitPrice, int Quantity);

/// <summary>Projection used by "list my orders" (no lines, no address: smaller response, fewer RUs).</summary>
internal sealed record OrderSummaryRow(Guid Id, OrderStatus Status, DateTimeOffset OrderDate, DateTimeOffset? ShippedDate, decimal Total, int LineCount);

/// <summary>Read-model document in 'order-processing'. id = orderId, so a replay overwrites the same item.</summary>
internal sealed record OrderProcessingDocument(string Id, string ShippedDay, Guid OrderId, DateTimeOffset OrderDate, DateTimeOffset ShippedDate, double ProcessingMinutes)
{
    public static string DayKey(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static OrderProcessingDocument FromEntry(OrderProcessingEntry e)
        => new(e.OrderId.ToString(), DayKey(e.ShippedDay), e.OrderId, e.OrderDate.ToUniversalTime(), e.ShippedDate.ToUniversalTime(), e.ProcessingMinutes);
}

internal sealed record DailyStatsRow(int OrderCount, double? AverageMinutes, double? MinMinutes, double? MaxMinutes);

/// <summary>
/// Anonymous review: no user id, no e-mail, no IP. YearMonth is stored for later analytics by marketing
/// (and is the second level of a hierarchical partition key if a product ever becomes too hot).
/// </summary>
internal sealed record ReviewDocument(Guid Id, Guid ProductId, int Rating, string? Title, string Body, string Alias, DateTimeOffset CreatedUtc, string YearMonth)
{
    public static ReviewDocument FromDomain(Review r) => new(
        r.Id, r.ProductId, r.Rating, r.Title, r.Body, r.Alias, r.CreatedUtc.ToUniversalTime(),
        r.CreatedUtc.UtcDateTime.ToString("yyyy-MM", CultureInfo.InvariantCulture));
}
