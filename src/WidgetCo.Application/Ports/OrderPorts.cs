using WidgetCo.Application.Common.Models;
using WidgetCo.Application.Orders.Dtos;
using WidgetCo.Application.Orders.Messages;
using WidgetCo.Application.Orders.ReadModel;
using WidgetCo.Domain.Orders;

namespace WidgetCo.Application.Ports;

// PORTS (interfaces) owned by the business tier. Infrastructure provides the ADAPTERS (Cosmos, Queue...).
// Handlers only depend on these interfaces, so they can be unit tested with NSubstitute fakes and the
// storage technology can be swapped without touching business code (loose coupling).

/// <summary>CQRS write side entry point: commands are put on Azure Queue Storage instead of written directly.</summary>
public interface IOrderCommandQueue
{
    Task EnqueuePlaceOrderAsync(PlaceOrderMessage message, CancellationToken cancellationToken);
    Task EnqueueShipOrderAsync(ShipOrderMessage message, CancellationToken cancellationToken);
}

/// <summary>An order together with its storage version (Cosmos ETag) for optimistic concurrency.</summary>
public sealed record VersionedOrder(Order Order, string ETag);

/// <summary>WRITE repository for the Cosmos 'orders' container (partition key /customerId).</summary>
public interface IOrderWriteRepository
{
    /// <summary>Creates the order. Returns false when it already exists (duplicate queue delivery), which is not an error.</summary>
    Task<bool> TryCreateAsync(Order order, CancellationToken cancellationToken);

    /// <summary>Point read by id + partition key (the cheapest Cosmos operation).</summary>
    Task<VersionedOrder?> GetAsync(Guid customerId, Guid orderId, CancellationToken cancellationToken);

    /// <summary>Replaces the order only if the ETag still matches; otherwise throws ConcurrencyException.</summary>
    Task ReplaceAsync(Order order, string etag, CancellationToken cancellationToken);
}

/// <summary>READ repository for the Cosmos 'orders' container. Returns DTOs, never domain objects.</summary>
public interface IOrderReadRepository
{
    Task<OrderDto?> GetAsync(Guid customerId, Guid orderId, CancellationToken cancellationToken);

    /// <summary>Single-partition query (all orders of one customer share the partition key), newest first.</summary>
    Task<TokenPage<OrderSummaryDto>> ListByCustomerAsync(Guid customerId, string? continuationToken, int pageSize, CancellationToken cancellationToken);
}

/// <summary>WRITE side of the 'order-processing' read model (only used by the change-feed projection).</summary>
public interface IOrderProcessingWriteRepository
{
    Task UpsertAsync(OrderProcessingEntry entry, CancellationToken cancellationToken);
}

/// <summary>READ side of the 'order-processing' read model (partition key /shippedDay).</summary>
public interface IOrderProcessingReadRepository
{
    /// <summary>Aggregates one day in a single-partition query.</summary>
    Task<DailyProcessingStats> GetDailyStatsAsync(DateOnly day, CancellationToken cancellationToken);
}
