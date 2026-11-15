using WidgetCo.Domain.Common;

namespace WidgetCo.Domain.Products;

/// <summary>
/// Metadata of a product image. The image BYTES live in Blob Storage; SQL only keeps the blob name,
/// content type and size. Binary data in SQL would bloat the relational database and its backups.
/// </summary>
public sealed class ProductImage
{
    public const long MaxSizeBytes = 5 * 1024 * 1024;

    private ProductImage() { } // for EF Core

    internal ProductImage(Guid id, Guid productId, string blobName, string contentType, long sizeBytes, DateTimeOffset createdUtc)
    {
        if (sizeBytes is <= 0 or > MaxSizeBytes)
            throw new DomainException($"An image must be between 1 byte and {MaxSizeBytes / (1024 * 1024)} MB.");

        Id = Guard.NotEmpty(id, nameof(Id));
        ProductId = Guard.NotEmpty(productId, nameof(ProductId));
        BlobName = Guard.Required(blobName, nameof(BlobName), 300);
        ContentType = Guard.Required(contentType, nameof(ContentType), 100);
        SizeBytes = sizeBytes;
        CreatedUtc = createdUtc;
    }

    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public string BlobName { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public long SizeBytes { get; private set; }
    public DateTimeOffset CreatedUtc { get; private set; }
}
