using Shouldly;
using WidgetCo.Domain.Common;
using WidgetCo.Domain.Products;

namespace WidgetCo.Domain.Tests.Products;

public class ProductTests
{
    private static Product NewProduct(decimal price = 19.95m)
        => Product.Create(Guid.NewGuid(), 1, "Widget Pro", "A very good widget",
            new Dictionary<string, string> { ["Weight"] = "250 g" }, price);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Price_must_be_greater_than_zero(decimal price)
    {
        Should.Throw<DomainException>(() => NewProduct(price));
    }

    [Fact]
    public void New_product_is_active()
    {
        NewProduct().IsActive.ShouldBeTrue();
    }

    [Fact]
    public void CreateOrderLine_snapshots_name_and_price()
    {
        var product = NewProduct(price: 12.50m);

        var line = product.CreateOrderLine(4);

        line.ProductId.ShouldBe(product.Id);
        line.ProductName.ShouldBe("Widget Pro");
        line.UnitPrice.ShouldBe(12.50m);
        line.Quantity.ShouldBe(4);
    }

    [Fact]
    public void Inactive_product_cannot_be_ordered()
    {
        var product = NewProduct();
        product.Update(product.Name, product.Description, product.Specifications, product.Price, isActive: false);

        Should.Throw<DomainException>(() => product.CreateOrderLine(1)).Message.ShouldContain("no longer available");
    }

    [Fact]
    public void Update_with_invalid_price_is_rejected()
    {
        var product = NewProduct();

        Should.Throw<DomainException>(() => product.Update("Widget", null, null, 0m, true));
    }

    [Fact]
    public void AddImage_stores_metadata_only()
    {
        var product = NewProduct();
        var imageId = Guid.NewGuid();

        var image = product.AddImage(imageId, $"{product.Id}/{imageId}.png", "image/png", 1024, TestData.Now);

        product.Images.ShouldHaveSingleItem().ShouldBe(image);
        image.BlobName.ShouldBe($"{product.Id}/{imageId}.png");
        image.ProductId.ShouldBe(product.Id);
    }

    [Fact]
    public void A_product_can_have_at_most_10_images()
    {
        var product = NewProduct();
        for (var i = 0; i < Product.MaxImages; i++)
            product.AddImage(Guid.NewGuid(), $"blob-{i}.png", "image/png", 1024, TestData.Now);

        Should.Throw<DomainException>(() => product.AddImage(Guid.NewGuid(), "one-too-many.png", "image/png", 1024, TestData.Now));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(ProductImage.MaxSizeBytes + 1)]
    public void Image_size_must_be_between_1_byte_and_5_MB(long size)
    {
        Should.Throw<DomainException>(() => NewProduct().AddImage(Guid.NewGuid(), "x.png", "image/png", size, TestData.Now));
    }
}
