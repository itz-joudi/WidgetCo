namespace WidgetCo.Application.Common;

/// <summary>
/// Central place for id generation, because the right GUID version depends on the STORE the id is used in:
///
/// - Cosmos DB HASHES the partition key, so the id's shape does not matter for distribution. For orders and
///   reviews we use time-ordered GUID v7: they sort by creation time, which is handy for debugging.
/// - Table Storage and Blob Storage partition by key RANGE. Time-ordered keys would make every new user /
///   image land at the "end" of the key range on the same partition server (the "append-only" anti-pattern),
///   creating a hot partition. User ids (Table PartitionKey) and product/image ids (blob-name prefix)
///   are therefore RANDOM GUID v4, which spreads load evenly.
/// </summary>
public static class Ids
{
    public static Guid NewOrderId() => Guid.CreateVersion7();
    public static Guid NewReviewId() => Guid.CreateVersion7();

    public static Guid NewUserId() => Guid.NewGuid();
    public static Guid NewProductId() => Guid.NewGuid();
    public static Guid NewImageId() => Guid.NewGuid();
}
