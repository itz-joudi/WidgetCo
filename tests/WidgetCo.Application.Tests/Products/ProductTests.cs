using FluentValidation;
using FluentValidation.TestHelper;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using WidgetCo.Application.Common.Exceptions;
using WidgetCo.Application.Ports;
using WidgetCo.Application.Products.Commands.CreateProduct;
using WidgetCo.Application.Products.Commands.UpdateProduct;
using WidgetCo.Application.Products.Commands.UploadProductImage;
using WidgetCo.Application.Products.Dtos;
using WidgetCo.Application.Products.Queries.GetProduct;
using WidgetCo.Application.Products.Queries.ListProducts;
using WidgetCo.Domain.Products;
using static WidgetCo.Application.Tests.TestData;

namespace WidgetCo.Application.Tests.Products;

public class CreateAndUpdateProductTests
{
    private readonly IProductWriteRepository _products = Substitute.For<IProductWriteRepository>();

    [Fact]
    public async Task Create_with_unknown_category_is_a_validation_error()
    {
        _products.CategoryExistsAsync(42, Arg.Any<CancellationToken>()).Returns(false);

        await Should.ThrowAsync<ValidationException>(() => new CreateProductHandler(_products)
            .Handle(new CreateProductCommand(42, "Widget", null, null, 10m), CancellationToken.None));

        await _products.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Create_adds_an_active_product_and_returns_its_id()
    {
        _products.CategoryExistsAsync(1, Arg.Any<CancellationToken>()).Returns(true);

        var id = await new CreateProductHandler(_products)
            .Handle(new CreateProductCommand(1, "Widget", null, null, 10m), CancellationToken.None);

        await _products.Received(1).AddAsync(Arg.Is<Product>(p => p.Id == id && p.IsActive && p.Price == 10m), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_passes_the_clients_version_for_optimistic_concurrency()
    {
        var product = NewProduct();
        _products.GetAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        await new UpdateProductHandler(_products).Handle(
            new UpdateProductCommand(product.Id, "Widget 2", null, null, 25m, true, "AAAAAAAAB9E="), CancellationToken.None);

        product.Price.ShouldBe(25m);
        await _products.Received(1).UpdateAsync(product, "AAAAAAAAB9E=", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_of_unknown_product_gives_not_found()
    {
        await Should.ThrowAsync<NotFoundException>(() => new UpdateProductHandler(_products).Handle(
            new UpdateProductCommand(Guid.NewGuid(), "Widget", null, null, 25m, true, "v1"), CancellationToken.None));
    }

    [Fact]
    public void Update_without_version_is_rejected()
        => new UpdateProductValidator().TestValidate(new UpdateProductCommand(Guid.NewGuid(), "Widget", null, null, 25m, true, ""))
            .ShouldHaveValidationErrorFor(c => c.Version);

    [Theory]
    [InlineData(0)]
    [InlineData(10.123)]
    public void Invalid_price_is_rejected(decimal price)
        => new CreateProductValidator().TestValidate(new CreateProductCommand(1, "Widget", null, null, price))
            .ShouldHaveValidationErrorFor(c => c.Price);
}

public class UploadProductImageTests
{
    private readonly IProductWriteRepository _products = Substitute.For<IProductWriteRepository>();
    private readonly IProductImageStore _images = Substitute.For<IProductImageStore>();

    private UploadProductImageHandler Handler() => new(_products, _images, new FixedTimeProvider(Now));

    private static UploadProductImageCommand Command(Guid productId, string contentType = "image/png", long size = 2048)
        => new(productId, contentType, size, new MemoryStream(new byte[16]));

    [Fact]
    public async Task Uploads_bytes_to_blob_and_stores_only_metadata_in_sql()
    {
        var product = NewProduct();
        _products.GetAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var imageId = await Handler().Handle(Command(product.Id), CancellationToken.None);

        var expectedBlob = $"{product.Id}/{imageId}.png";
        await _images.Received(1).UploadAsync(expectedBlob, Arg.Any<Stream>(), "image/png", Arg.Any<CancellationToken>());
        await _products.Received(1).UpdateAsync(product, null, Arg.Any<CancellationToken>());
        product.Images.ShouldHaveSingleItem().BlobName.ShouldBe(expectedBlob);
    }

    [Fact]
    public async Task Blob_is_deleted_again_when_saving_the_metadata_fails()
    {
        var product = NewProduct();
        _products.GetAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);
        _products.UpdateAsync(product, null, Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("SQL down"));

        await Should.ThrowAsync<InvalidOperationException>(() => Handler().Handle(Command(product.Id), CancellationToken.None));

        await _images.Received(1).DeleteAsync(Arg.Is<string>(b => b.StartsWith(product.Id.ToString())), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Unknown_product_uploads_nothing()
    {
        await Should.ThrowAsync<NotFoundException>(() => Handler().Handle(Command(Guid.NewGuid()), CancellationToken.None));

        await _images.DidNotReceiveWithAnyArgs().UploadAsync(default!, default!, default!, default);
    }

    [Theory]
    [InlineData("image/gif", 1024)]
    [InlineData("application/pdf", 1024)]
    [InlineData("image/png", ProductImage.MaxSizeBytes + 1)]
    [InlineData("image/png", 0)]
    public void Wrong_type_or_size_is_rejected(string contentType, long size)
        => new UploadProductImageValidator().TestValidate(Command(Guid.NewGuid(), contentType, size)).IsValid.ShouldBeFalse();
}

public class ProductQueryTests
{
    [Fact]
    public async Task GetProduct_returns_short_lived_read_urls_instead_of_bytes()
    {
        var products = Substitute.For<IProductReadRepository>();
        var signer = Substitute.For<IProductImageUrlSigner>();
        var id = Guid.NewGuid();
        products.GetDetailsAsync(id, Arg.Any<CancellationToken>()).Returns(new ProductDetailsData(id, 1, "Widgets", "Widget",
            null, new Dictionary<string, string>(), 10m, true, "v1", [new ProductImageData(Guid.NewGuid(), $"{id}/a.png", "image/png", 100)]));
        signer.GetReadUriAsync($"{id}/a.png", GetProductHandler.ImageUrlLifetime, Arg.Any<CancellationToken>())
            .Returns(new Uri("https://example.blob.core.windows.net/product-images/a.png?sig=x"));

        var result = await new GetProductHandler(products, signer).Handle(new GetProductQuery(id), CancellationToken.None);

        result.Images.ShouldHaveSingleItem().Url.Query.ShouldContain("sig=");
        GetProductHandler.ImageUrlLifetime.ShouldBe(TimeSpan.FromMinutes(15));
    }

    [Fact]
    public async Task GetProduct_of_unknown_product_gives_not_found()
    {
        await Should.ThrowAsync<NotFoundException>(() => new GetProductHandler(Substitute.For<IProductReadRepository>(),
            Substitute.For<IProductImageUrlSigner>()).Handle(new GetProductQuery(Guid.NewGuid()), CancellationToken.None));
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 51)]
    public void Paging_is_mandatory_and_capped_at_50(int page, int pageSize)
        => new ListProductsValidator().TestValidate(new ListProductsQuery(null, page, pageSize)).IsValid.ShouldBeFalse();
}
