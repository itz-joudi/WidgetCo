using System.Net;
using Microsoft.Azure.Cosmos;
using WidgetCo.Application.Common.Exceptions;
using WidgetCo.Application.Common.Models;
using WidgetCo.Application.Orders.Dtos;
using WidgetCo.Application.Orders.ReadModel;
using WidgetCo.Application.Ports;
using WidgetCo.Application.Reviews.Dtos;
using WidgetCo.Domain.Orders;
using WidgetCo.Domain.Reviews;

namespace WidgetCo.Infrastructure.Cosmos;

// Cosmos SDK exceptions are translated into Application exceptions here, so no SDK type leaks upwards.
// Every call passes the partition key explicitly: Cosmos can then route it to exactly one partition.

/// <summary>WRITE repository for 'orders'.</summary>
internal sealed class CosmosOrderWriteRepository(CosmosDb cosmos) : IOrderWriteRepository
{
    // We never need the written document back: skipping it saves bandwidth (not RUs) on every write.
    private static readonly ItemRequestOptions NoContent = new() { EnableContentResponseOnWrite = false };

    public async Task<bool> TryCreateAsync(Order order, CancellationToken cancellationToken)
    {
        try
        {
            await cosmos.Orders.CreateItemAsync(OrderDocument.FromDomain(order), Pk(order.CustomerId), NoContent, cancellationToken);
            return true;
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
        {
            // Same id already exists = the same queue message was delivered twice. Idempotent: not an error.
            return false;
        }
    }

    public async Task<VersionedOrder?> GetAsync(Guid customerId, Guid orderId, CancellationToken cancellationToken)
    {
        try
        {
            // POINT READ (id + partition key): ~1 RU for a 1 KB document, the cheapest operation Cosmos has.
            var response = await cosmos.Orders.ReadItemAsync<OrderDocument>(orderId.ToString(), Pk(customerId), cancellationToken: cancellationToken);
            return new VersionedOrder(response.Resource.ToDomain(), response.ETag);
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task ReplaceAsync(Order order, string etag, CancellationToken cancellationToken)
    {
        try
        {
            // Optimistic concurrency: the replace only succeeds if nobody changed the document since we read it.
            await cosmos.Orders.ReplaceItemAsync(OrderDocument.FromDomain(order), order.Id.ToString(), Pk(order.CustomerId),
                new ItemRequestOptions { IfMatchEtag = etag, EnableContentResponseOnWrite = false }, cancellationToken);
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.PreconditionFailed)
        {
            throw new ConcurrencyException($"Order '{order.Id}' was changed concurrently.", ex);
        }
    }

    private static PartitionKey Pk(Guid customerId) => new(customerId.ToString());
}

/// <summary>READ repository for 'orders'. Maps documents straight to DTOs (no domain objects on the read side).</summary>
internal sealed class CosmosOrderReadRepository(CosmosDb cosmos) : IOrderReadRepository
{
    public async Task<OrderDto?> GetAsync(Guid customerId, Guid orderId, CancellationToken cancellationToken)
    {
        try
        {
            var response = await cosmos.Orders.ReadItemAsync<OrderDocument>(orderId.ToString(), new PartitionKey(customerId.ToString()),
                cancellationToken: cancellationToken);
            return response.Resource.ToDto();
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<TokenPage<OrderSummaryDto>> ListByCustomerAsync(Guid customerId, string? continuationToken, int pageSize, CancellationToken cancellationToken)
    {
        // Single-partition query (PartitionKey in the request options) + range index on /orderDate for the sort.
        var query = new QueryDefinition(
                "SELECT c.id, c.status, c.orderDate, c.shippedDate, c.total, ARRAY_LENGTH(c.lines) AS lineCount " +
                "FROM c WHERE c.customerId = @customerId ORDER BY c.orderDate DESC")
            .WithParameter("@customerId", customerId.ToString());

        var page = await CosmosPaging.ReadPageAsync<OrderSummaryRow>(cosmos.Orders, query, customerId.ToString(), continuationToken, pageSize, cancellationToken);
        return new TokenPage<OrderSummaryDto>(
            page.Items.Select(r => new OrderSummaryDto(r.Id, r.Status.ToString(), r.OrderDate, r.ShippedDate, r.LineCount, r.Total)).ToList(),
            page.ContinuationToken);
    }
}

/// <summary>WRITE side of the 'order-processing' read model (called by the change-feed Function).</summary>
internal sealed class CosmosOrderProcessingWriteRepository(CosmosDb cosmos) : IOrderProcessingWriteRepository
{
    public Task UpsertAsync(OrderProcessingEntry entry, CancellationToken cancellationToken)
    {
        var document = OrderProcessingDocument.FromEntry(entry);
        return cosmos.OrderProcessing.UpsertItemAsync(document, new PartitionKey(document.ShippedDay),
            new ItemRequestOptions { EnableContentResponseOnWrite = false }, cancellationToken);
    }
}

/// <summary>READ side of the 'order-processing' read model.</summary>
internal sealed class CosmosOrderProcessingReadRepository(CosmosDb cosmos) : IOrderProcessingReadRepository
{
    public async Task<DailyProcessingStats> GetDailyStatsAsync(DateOnly day, CancellationToken cancellationToken)
    {
        // Aggregation happens INSIDE Cosmos, within one partition: only one small row comes back.
        var query = new QueryDefinition(
            "SELECT COUNT(1) AS orderCount, AVG(c.processingMinutes) AS averageMinutes, " +
            "MIN(c.processingMinutes) AS minMinutes, MAX(c.processingMinutes) AS maxMinutes FROM c");

        var page = await CosmosPaging.ReadPageAsync<DailyStatsRow>(cosmos.OrderProcessing, query, OrderProcessingDocument.DayKey(day),
            continuationToken: null, pageSize: 1, cancellationToken);

        var row = page.Items.FirstOrDefault();
        return row is null || row.OrderCount == 0
            ? new DailyProcessingStats(day, 0, null, null, null)
            : new DailyProcessingStats(day, row.OrderCount, Round(row.AverageMinutes), Round(row.MinMinutes), Round(row.MaxMinutes));
    }

    private static double? Round(double? value) => value is null ? null : Math.Round(value.Value, 2);
}

/// <summary>WRITE repository for 'reviews'.</summary>
internal sealed class CosmosReviewWriteRepository(CosmosDb cosmos) : IReviewWriteRepository
{
    public Task AddAsync(Review review, CancellationToken cancellationToken)
        => cosmos.Reviews.CreateItemAsync(ReviewDocument.FromDomain(review), new PartitionKey(review.ProductId.ToString()),
            new ItemRequestOptions { EnableContentResponseOnWrite = false }, cancellationToken);
}

/// <summary>READ repository for 'reviews': newest first, continuation-token paging, one partition per product.</summary>
internal sealed class CosmosReviewReadRepository(CosmosDb cosmos) : IReviewReadRepository
{
    public async Task<TokenPage<ReviewDto>> ListByProductAsync(Guid productId, string? continuationToken, int pageSize, CancellationToken cancellationToken)
    {
        var query = new QueryDefinition("SELECT * FROM c WHERE c.productId = @productId ORDER BY c.createdUtc DESC")
            .WithParameter("@productId", productId.ToString());

        var page = await CosmosPaging.ReadPageAsync<ReviewDocument>(cosmos.Reviews, query, productId.ToString(), continuationToken, pageSize, cancellationToken);
        return new TokenPage<ReviewDto>(
            page.Items.Select(r => new ReviewDto(r.Id, r.ProductId, r.Rating, r.Title, r.Body, r.Alias, r.CreatedUtc)).ToList(),
            page.ContinuationToken);
    }
}

internal static class CosmosPaging
{
    /// <summary>
    /// Reads exactly ONE page of a single-partition query and returns the token for the next page.
    /// Cosmos continuation tokens are JSON; we hand them out Base64Url-encoded so clients can put them in a
    /// query string as an opaque value.
    /// </summary>
    public static async Task<TokenPage<T>> ReadPageAsync<T>(Container container, QueryDefinition query, string partitionKey,
        string? continuationToken, int pageSize, CancellationToken cancellationToken)
    {
        var cosmosToken = Decode(continuationToken);
        using var iterator = container.GetItemQueryIterator<T>(query, cosmosToken,
            new QueryRequestOptions { PartitionKey = new PartitionKey(partitionKey), MaxItemCount = pageSize });

        if (!iterator.HasMoreResults)
            return new TokenPage<T>([], null);

        try
        {
            var response = await iterator.ReadNextAsync(cancellationToken);
            return new TokenPage<T>(response.ToList(), Encode(response.ContinuationToken));
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.BadRequest && cosmosToken is not null)
        {
            throw InvalidToken();
        }
    }

    private static string? Encode(string? token)
        => token is null ? null : System.Buffers.Text.Base64Url.EncodeToString(System.Text.Encoding.UTF8.GetBytes(token));

    private static string? Decode(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return null;
        try
        {
            return System.Text.Encoding.UTF8.GetString(System.Buffers.Text.Base64Url.DecodeFromChars(token));
        }
        catch (FormatException)
        {
            throw InvalidToken();
        }
    }

    // A tampered or outdated token is the client's mistake (400), not a server error.
    private static FluentValidation.ValidationException InvalidToken()
        => new([new FluentValidation.Results.ValidationFailure("continuationToken", "The continuation token is invalid or expired.")]);
}
