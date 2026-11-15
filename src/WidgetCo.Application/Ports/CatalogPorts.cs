using WidgetCo.Application.Common.Models;
using WidgetCo.Application.Products.Dtos;
using WidgetCo.Application.Reviews.Dtos;
using WidgetCo.Domain.Products;
using WidgetCo.Domain.Reviews;
using WidgetCo.Domain.Users;

namespace WidgetCo.Application.Ports;

/// <summary>WRITE repository for the product catalog (Azure SQL). Works with domain entities.</summary>
public interface IProductWriteRepository
{
    Task<Product?> GetAsync(Guid productId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Product>> GetManyAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken);
    Task<bool> CategoryExistsAsync(int categoryId, CancellationToken cancellationToken);
    Task AddAsync(Product product, CancellationToken cancellationToken);

    /// <summary>
    /// Saves changes. When <paramref name="expectedVersion"/> is given, the SQL rowversion must still match
    /// (optimistic concurrency), otherwise ConcurrencyException is thrown.
    /// </summary>
    Task UpdateAsync(Product product, string? expectedVersion, CancellationToken cancellationToken);
}

/// <summary>READ repository for the catalog: no tracking, projections straight to DTOs, mandatory paging.</summary>
public interface IProductReadRepository
{
    Task<PagedResult<ProductSummaryDto>> ListAsync(int? categoryId, int page, int pageSize, CancellationToken cancellationToken);
    Task<ProductDetailsData?> GetDetailsAsync(Guid productId, CancellationToken cancellationToken);
    Task<bool> ExistsAsync(Guid productId, CancellationToken cancellationToken);
}

/// <summary>Blob Storage for image bytes (write side).</summary>
public interface IProductImageStore
{
    Task UploadAsync(string blobName, Stream content, string contentType, CancellationToken cancellationToken);
    Task DeleteAsync(string blobName, CancellationToken cancellationToken);
}

/// <summary>Creates short-lived read-only links (SAS) so clients download images directly from Blob Storage.</summary>
public interface IProductImageUrlSigner
{
    Task<Uri> GetReadUriAsync(string blobName, TimeSpan lifetime, CancellationToken cancellationToken);
}

/// <summary>WRITE repository for the Cosmos 'reviews' container (partition key /productId).</summary>
public interface IReviewWriteRepository
{
    Task AddAsync(Review review, CancellationToken cancellationToken);
}

/// <summary>READ repository for reviews: single-partition query per product with continuation-token paging.</summary>
public interface IReviewReadRepository
{
    Task<TokenPage<ReviewDto>> ListByProductAsync(Guid productId, string? continuationToken, int pageSize, CancellationToken cancellationToken);
}

/// <summary>
/// Boundary to the user store (Table Storage), which is SHARED with another Wiley and Co department.
/// It is deliberately one small interface: the shop only needs "look up a user" and "register a user",
/// and in production this could be replaced by the conglomerate's identity service without touching
/// any handler.
/// </summary>
public interface IUserDirectory
{
    Task<UserProfile?> GetAsync(Guid userId, CancellationToken cancellationToken);
    Task CreateAsync(UserProfile user, CancellationToken cancellationToken);
}
