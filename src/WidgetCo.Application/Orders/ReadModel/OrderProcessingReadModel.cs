using WidgetCo.Domain.Orders;

namespace WidgetCo.Application.Orders.ReadModel;

/// <summary>
/// The fields of an order document that the change feed hands to the projection Function.
/// Only what the projection needs, so the contract stays small and stable.
/// </summary>
public sealed record OrderChange(Guid Id, Guid CustomerId, string Status, DateTimeOffset OrderDate, DateTimeOffset? ShippedDate);

/// <summary>
/// One document in the 'order-processing' READ MODEL (CQRS query side). The processing time is
/// PRE-COMPUTED when the order is shipped, so the metrics query only has to aggregate numbers.
/// Partition key = ShippedDay ("yyyy-MM-dd"): "stats for day X" is a single-partition query.
/// One document per order (id = orderId) instead of one counter per day: concurrent writers never
/// fight over the same document, and replays simply overwrite the same item (upsert = idempotent).
/// </summary>
public sealed record OrderProcessingEntry(Guid OrderId, DateOnly ShippedDay, DateTimeOffset OrderDate, DateTimeOffset ShippedDate, double ProcessingMinutes)
{
    public static OrderProcessingEntry Create(Guid orderId, DateTimeOffset orderDate, DateTimeOffset shippedDate) => new(
        orderId,
        DateOnly.FromDateTime(shippedDate.UtcDateTime),
        orderDate,
        shippedDate,
        Math.Round((shippedDate - orderDate).TotalMinutes, 2));

    public static bool IsShipped(OrderChange change)
        => change.ShippedDate is not null && string.Equals(change.Status, nameof(OrderStatus.Shipped), StringComparison.OrdinalIgnoreCase);
}

/// <summary>Aggregated numbers for one day, computed by Cosmos inside a single partition.</summary>
public sealed record DailyProcessingStats(DateOnly Day, int OrderCount, double? AverageMinutes, double? MinMinutes, double? MaxMinutes);
