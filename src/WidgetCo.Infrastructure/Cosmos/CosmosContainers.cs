using Microsoft.Azure.Cosmos;

namespace WidgetCo.Infrastructure.Cosmos;

/// <summary>
/// The physical design of the Cosmos DB database: one container per access pattern, each with a partition key
/// chosen for how the data is READ, and an OPT-IN indexing policy (exclude "/*", include only the paths we
/// filter or sort on). Every indexed path costs RUs on every write, so not indexing order lines, addresses
/// or review bodies makes each write cheaper. infra/main.bicep declares the same settings for Azure.
/// NOTE: the local emulator ignores custom indexing policies; the RU effect must be measured on Azure.
/// </summary>
public static class CosmosContainers
{
    /// <summary>
    /// pk /customerId: high cardinality (one value per customer) so writes spread evenly over physical
    /// partitions; "get order" is a point read and "my orders" a single-partition query. A single customer
    /// will never get near the 20 GB / 10,000 RU/s limit of one logical partition.
    /// </summary>
    public const string Orders = "orders";

    /// <summary>
    /// Read model, pk /shippedDay ("yyyy-MM-dd"): the metric is asked per day / date range, so one day is one
    /// partition and N days are N cheap single-partition aggregates. One document per order: no hot counter.
    /// </summary>
    public const string OrderProcessing = "order-processing";

    /// <summary>
    /// pk /productId: reviews are always shown per product, so listing is single-partition. Risk: a very popular
    /// product becomes a hot partition; the fix is a hierarchical key (/productId, /yearMonth), see DATA-DESIGN.md.
    /// </summary>
    public const string Reviews = "reviews";

    /// <summary>Bookkeeping for the change-feed trigger (which documents each Function instance has processed).</summary>
    public const string Leases = "leases";

    public static IEnumerable<ContainerProperties> Definitions()
    {
        yield return Container(Orders, "/customerId", "/customerId/?", "/orderDate/?", "/status/?");
        yield return Container(OrderProcessing, "/shippedDay", "/processingMinutes/?");
        yield return Container(Reviews, "/productId", "/productId/?", "/createdUtc/?", "/rating/?");
        yield return new ContainerProperties(Leases, "/id");
    }

    private static ContainerProperties Container(string id, string partitionKeyPath, params string[] indexedPaths)
    {
        var properties = new ContainerProperties(id, partitionKeyPath)
        {
            IndexingPolicy = new IndexingPolicy { Automatic = true, IndexingMode = IndexingMode.Consistent },
        };

        foreach (var path in indexedPaths)
            properties.IndexingPolicy.IncludedPaths.Add(new IncludedPath { Path = path });
        properties.IndexingPolicy.ExcludedPaths.Add(new ExcludedPath { Path = "/*" });

        return properties;
    }
}
