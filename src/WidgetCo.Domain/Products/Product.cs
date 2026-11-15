using WidgetCo.Domain.Common;
using WidgetCo.Domain.Orders;

namespace WidgetCo.Domain.Products;

/// <summary>
/// Product in the catalog (stored in Azure SQL). The optimistic-concurrency token (rowversion)
/// is a persistence concern and is therefore NOT part of this class; EF Core keeps it as a shadow property.
/// </summary>
public sealed class Product
{
    public const int MaxImages = 10;
    public const int MaxSpecifications = 50;

    private readonly List<ProductImage> _images = [];

    private Product() { } // for EF Core

    private Product(Guid id, int categoryId)
    {
        Id = Guard.NotEmpty(id, nameof(Id));
        CategoryId = categoryId;
    }

    public Guid Id { get; private set; }
    public int CategoryId { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }

    /// <summary>Free-form specs (e.g. "Weight" -> "250 g"). Stored as a JSON column in SQL.</summary>
    public IReadOnlyDictionary<string, string> Specifications { get; private set; } = new Dictionary<string, string>();

    public decimal Price { get; private set; }
    public bool IsActive { get; private set; }
    public IReadOnlyList<ProductImage> Images => _images;

    public static Product Create(Guid id, int categoryId, string name, string? description,
        IReadOnlyDictionary<string, string>? specifications, decimal price)
    {
        var product = new Product(id, categoryId) { IsActive = true };
        product.SetDetails(name, description, specifications, price);
        return product;
    }

    public void Update(string name, string? description, IReadOnlyDictionary<string, string>? specifications, decimal price, bool isActive)
    {
        SetDetails(name, description, specifications, price);
        IsActive = isActive;
    }

    /// <summary>
    /// Business rule: an inactive product cannot be ordered. Name and price are snapshotted into the line.
    /// </summary>
    public OrderLine CreateOrderLine(int quantity)
    {
        if (!IsActive)
            throw new DomainException($"Product '{Name}' is no longer available and cannot be ordered.");

        return new OrderLine(Id, Name, Price, quantity);
    }

    public ProductImage AddImage(Guid imageId, string blobName, string contentType, long sizeBytes, DateTimeOffset createdUtc)
    {
        if (_images.Count >= MaxImages)
            throw new DomainException($"A product can have at most {MaxImages} images.");

        var image = new ProductImage(imageId, Id, blobName, contentType, sizeBytes, createdUtc);
        _images.Add(image);
        return image;
    }

    private void SetDetails(string name, string? description, IReadOnlyDictionary<string, string>? specifications, decimal price)
    {
        if (price <= 0)
            throw new DomainException("Price must be greater than 0.");

        var specs = specifications ?? new Dictionary<string, string>();
        if (specs.Count > MaxSpecifications)
            throw new DomainException($"A product can have at most {MaxSpecifications} specifications.");

        Name = Guard.Required(name, nameof(Name), 200);
        Description = Guard.Optional(description, nameof(Description), 4000);
        Specifications = new Dictionary<string, string>(specs);
        Price = price;
    }
}
