using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using WidgetCo.Application.Common.Exceptions;
using WidgetCo.Application.Common.Models;
using WidgetCo.Application.Ports;
using WidgetCo.Application.Products.Dtos;
using WidgetCo.Domain.Products;

namespace WidgetCo.Infrastructure.Sql;

/// <summary>WRITE side of the catalog: loads tracked aggregates, saves with optimistic concurrency.</summary>
internal sealed class SqlProductWriteRepository(WidgetCoDbContext db) : IProductWriteRepository
{
    public Task<Product?> GetAsync(Guid productId, CancellationToken cancellationToken)
        => db.Products.Include(p => p.Images).FirstOrDefaultAsync(p => p.Id == productId, cancellationToken);

    // Used by PlaceOrder on the hot path: no tracking (nothing is saved) and no images (not needed).
    public async Task<IReadOnlyList<Product>> GetManyAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken)
        => await db.Products.AsNoTracking().Where(p => productIds.Contains(p.Id)).ToListAsync(cancellationToken);

    public Task<bool> CategoryExistsAsync(int categoryId, CancellationToken cancellationToken)
        => db.Categories.AnyAsync(c => c.Id == categoryId, cancellationToken);

    public async Task AddAsync(Product product, CancellationToken cancellationToken)
    {
        db.Products.Add(product);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(Product product, string? expectedVersion, CancellationToken cancellationToken)
    {
        if (expectedVersion is not null)
        {
            var entry = db.Entry(product);
            try
            {
                // EF adds "WHERE RowVersion = @original" to the UPDATE. 0 rows affected = someone else was first.
                entry.Property("RowVersion").OriginalValue = Convert.FromBase64String(expectedVersion);
            }
            catch (FormatException ex)
            {
                throw new ConcurrencyException("The product version is not valid; reload the product.", ex);
            }

            entry.State = EntityState.Modified; // always run the version check, even if no value changed
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyException($"Product '{product.Id}' was changed by someone else; reload it and try again.", ex);
        }
    }
}

/// <summary>READ side of the catalog: AsNoTracking, projections straight to DTOs, paging.</summary>
internal sealed class SqlProductReadRepository(WidgetCoDbContext db) : IProductReadRepository
{
    public async Task<PagedResult<ProductSummaryDto>> ListAsync(int? categoryId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.Products.AsNoTracking().Where(p => p.IsActive);
        if (categoryId is not null)
            query = query.Where(p => p.CategoryId == categoryId);

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(p => p.Name).ThenBy(p => p.Id) // stable order, otherwise pages can overlap
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new ProductSummaryDto(p.Id, p.CategoryId, p.Name, p.Price))
            .ToListAsync(cancellationToken);

        return new PagedResult<ProductSummaryDto>(items, page, pageSize, total);
    }

    public async Task<ProductDetailsData?> GetDetailsAsync(Guid productId, CancellationToken cancellationToken)
    {
        var row = await db.Products.AsNoTracking()
            .Where(p => p.Id == productId)
            .Select(p => new
            {
                p.Id,
                p.CategoryId,
                CategoryName = db.Categories.Where(c => c.Id == p.CategoryId).Select(c => c.Name).FirstOrDefault(),
                p.Name,
                p.Description,
                p.Specifications,
                p.Price,
                p.IsActive,
                RowVersion = EF.Property<byte[]>(p, "RowVersion"),
                Images = p.Images.Select(i => new ProductImageData(i.Id, i.BlobName, i.ContentType, i.SizeBytes)).ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        return row is null
            ? null
            : new ProductDetailsData(row.Id, row.CategoryId, row.CategoryName ?? "", row.Name, row.Description,
                row.Specifications, row.Price, row.IsActive, Convert.ToBase64String(row.RowVersion), row.Images);
    }

    public Task<bool> ExistsAsync(Guid productId, CancellationToken cancellationToken)
        => db.Products.AnyAsync(p => p.Id == productId, cancellationToken);
}

/// <summary>
/// Cache-aside decorator for the read-heavy catalog (Decorator pattern: the SQL repository does not know it
/// is cached). Browsing pages are served from memory for 30 seconds, which takes most read load off the
/// database at peak hours. In production with several API instances this would be Azure Cache for Redis.
/// Product DETAILS are not cached: they carry the concurrency version and freshly signed image URLs.
/// </summary>
internal sealed class CachedProductReadRepository(SqlProductReadRepository inner, IMemoryCache cache) : IProductReadRepository
{
    private static readonly TimeSpan ListTtl = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ExistsTtl = TimeSpan.FromMinutes(5);

    public async Task<PagedResult<ProductSummaryDto>> ListAsync(int? categoryId, int page, int pageSize, CancellationToken cancellationToken)
        => (await cache.GetOrCreateAsync($"products:list:{categoryId}:{page}:{pageSize}", e =>
        {
            e.AbsoluteExpirationRelativeToNow = ListTtl;
            return inner.ListAsync(categoryId, page, pageSize, cancellationToken);
        }))!;

    public Task<ProductDetailsData?> GetDetailsAsync(Guid productId, CancellationToken cancellationToken)
        => inner.GetDetailsAsync(productId, cancellationToken);

    public async Task<bool> ExistsAsync(Guid productId, CancellationToken cancellationToken)
    {
        // Only positive answers are cached, so a product created a second ago is never reported missing.
        var key = $"products:exists:{productId}";
        if (cache.TryGetValue(key, out bool _))
            return true;

        var exists = await inner.ExistsAsync(productId, cancellationToken);
        if (exists)
            cache.Set(key, true, ExistsTtl);
        return exists;
    }
}
