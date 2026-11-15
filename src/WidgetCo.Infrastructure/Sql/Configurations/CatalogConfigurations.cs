using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using WidgetCo.Domain.Products;

namespace WidgetCo.Infrastructure.Sql.Configurations;

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> b)
    {
        b.ToTable("Categories");
        b.HasKey(c => c.Id);
        b.Property(c => c.Name).HasMaxLength(100).IsRequired();
        b.HasIndex(c => c.Name).IsUnique();
        b.HasData(SeedData.Categories);
    }
}

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> b)
    {
        b.ToTable("Products", t =>
        {
            // Business rules also enforced by the database itself (defence in depth).
            t.HasCheckConstraint("CK_Products_Price_Positive", "[Price] > 0");
            t.HasCheckConstraint("CK_Products_Specifications_IsJson", "ISJSON([Specifications]) = 1");
        });

        b.HasKey(p => p.Id);
        b.Property(p => p.Id).ValueGeneratedNever(); // ids are chosen by the application (see Application/Common/Ids.cs)
        b.Property(p => p.Name).HasMaxLength(200).IsRequired();
        b.Property(p => p.Description).HasMaxLength(4000);
        b.Property(p => p.Price).HasPrecision(18, 2);

        // Specs are free-form key/value pairs (different per product type), so they are stored as a JSON
        // column instead of an extra EAV table. SQL can still query them with JSON_VALUE if ever needed.
        b.Property(p => p.Specifications)
            .HasConversion(SpecificationsJson.Converter, SpecificationsJson.Comparer)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        // Optimistic concurrency token. A SHADOW property: SQL needs it, the domain model does not.
        b.Property<byte[]>("RowVersion").IsRowVersion();

        b.HasOne<Category>().WithMany().HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);

        // Covering index for the most frequent query (product listing per category, only active products):
        // the seek uses (CategoryId, IsActive), the listing columns come from INCLUDE, no key lookups needed.
        b.HasIndex(p => new { p.CategoryId, p.IsActive })
            .HasDatabaseName("IX_Products_CategoryId_IsActive")
            .IncludeProperties(p => new { p.Name, p.Price });

        b.HasMany(p => p.Images).WithOne().HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(p => p.Images).HasField("_images").UsePropertyAccessMode(PropertyAccessMode.Field);

        b.HasData(SeedData.Products);
    }
}

internal sealed class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> b)
    {
        b.ToTable("ProductImages", t => t.HasCheckConstraint("CK_ProductImages_Size", "[SizeBytes] > 0 AND [SizeBytes] <= 5242880"));
        b.HasKey(i => i.Id);
        b.Property(i => i.Id).ValueGeneratedNever();
        b.Property(i => i.BlobName).HasMaxLength(300).IsRequired();
        b.Property(i => i.ContentType).HasMaxLength(100).IsRequired();
    }
}

internal static class SpecificationsJson
{
    public static string Serialize(IReadOnlyDictionary<string, string> value) => JsonSerializer.Serialize(value);

    public static IReadOnlyDictionary<string, string> Deserialize(string json)
        => JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? new Dictionary<string, string>();

    public static readonly ValueConverter<IReadOnlyDictionary<string, string>, string> Converter =
        new(v => Serialize(v), v => Deserialize(v));

    public static readonly ValueComparer<IReadOnlyDictionary<string, string>> Comparer =
        new((a, b) => Serialize(a!) == Serialize(b!), v => Serialize(v).GetHashCode(), v => Deserialize(Serialize(v)));
}
