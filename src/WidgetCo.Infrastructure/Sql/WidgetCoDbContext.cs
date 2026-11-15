using Microsoft.EntityFrameworkCore;
using WidgetCo.Domain.Products;

namespace WidgetCo.Infrastructure.Sql;

/// <summary>
/// The product catalog in Azure SQL Database (scenario: "product specification is kept in a traditional SQL
/// database"). Relational, read-heavy, low write volume. Image BYTES are not here, only their metadata.
/// </summary>
public sealed class WidgetCoDbContext(DbContextOptions<WidgetCoDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.ApplyConfigurationsFromAssembly(typeof(WidgetCoDbContext).Assembly);
}
