using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using WidgetCo.Application.Common.Exceptions;
using WidgetCo.Application.Products.Dtos;
using WidgetCo.Domain.Products;
using WidgetCo.Domain.Reviews;
using WidgetCo.Domain.Users;

namespace WidgetCo.Api.Tests;

public sealed class CatalogApiTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public CatalogApiTests() => _client = _factory.CreateClient();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Page_size_above_50_is_rejected()
    {
        var response = await _client.GetAsync("/api/products?pageSize=51");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Product_details_contain_signed_image_urls()
    {
        var id = Guid.NewGuid();
        _factory.ProductsRead.GetDetailsAsync(id, Arg.Any<CancellationToken>()).Returns(new ProductDetailsData(id, 1, "Widgets", "Widget",
            null, new Dictionary<string, string>(), 10m, true, "AAAAAAAAB9E=", [new ProductImageData(Guid.NewGuid(), $"{id}/a.png", "image/png", 10)]));
        _factory.Signer.GetReadUriAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(new Uri("https://example.blob.core.windows.net/product-images/a.png?sig=abc"));

        var body = await _client.GetFromJsonAsync<JsonElement>($"/api/products/{id}");

        body.GetProperty("images")[0].GetProperty("url").GetString().ShouldNotBeNull().ShouldContain("sig=abc");
        body.GetProperty("version").GetString().ShouldBe("AAAAAAAAB9E=");
    }

    [Fact]
    public async Task Uploading_a_png_returns_201_and_stores_the_blob()
    {
        var product = Product.Create(Guid.NewGuid(), 1, "Widget", null, null, 10m);
        _factory.ProductsWrite.GetAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var response = await _client.PostAsync($"/api/products/{product.Id}/images", Image("image/png"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        await _factory.Images.Received(1).UploadAsync(Arg.Is<string>(b => b.StartsWith($"{product.Id}/") && b.EndsWith(".png")),
            Arg.Any<Stream>(), "image/png", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Uploading_a_gif_returns_400()
    {
        var response = await _client.PostAsync($"/api/products/{Guid.NewGuid()}/images", Image("image/gif"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await _factory.Images.DidNotReceiveWithAnyArgs().UploadAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task Stale_product_version_returns_409()
    {
        var product = Product.Create(Guid.NewGuid(), 1, "Widget", null, null, 10m);
        _factory.ProductsWrite.GetAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);
        _factory.ProductsWrite.UpdateAsync(product, "old", Arg.Any<CancellationToken>()).ThrowsAsync(new ConcurrencyException("changed"));

        var response = await _client.PutAsJsonAsync($"/api/products/{product.Id}",
            new { name = "Widget", price = 12m, isActive = true, version = "old" });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Posting_a_review_returns_201_and_stores_it_without_personal_data()
    {
        var productId = Guid.NewGuid();
        _factory.ProductsRead.ExistsAsync(productId, Arg.Any<CancellationToken>()).Returns(true);

        var response = await _client.PostAsJsonAsync($"/api/products/{productId}/reviews", new { rating = 5, body = "Great!" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.Location!.AbsolutePath.ShouldBe($"/api/products/{productId}/reviews");
        await _factory.ReviewsWrite.Received(1).AddAsync(Arg.Is<Review>(r => r.Alias == Review.AnonymousAlias), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Review_with_an_email_address_returns_400()
    {
        var response = await _client.PostAsJsonAsync($"/api/products/{Guid.NewGuid()}/reviews",
            new { rating = 5, body = "mail me at jan@example.com" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Registering_a_user_returns_201_with_location()
    {
        var response = await _client.PostAsJsonAsync("/api/users", new
        {
            displayName = "Jan",
            email = "jan@example.com",
            address = new { street = "Street 1", city = "Haarlem", postalCode = "2011AB", country = "NL" },
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        response.Headers.Location!.AbsolutePath.ShouldBe($"/api/users/{id}");
        await _factory.Users.Received(1).CreateAsync(Arg.Is<UserProfile>(u => u.Id == id), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Health_endpoint_is_available()
    {
        (await _client.GetAsync("/health")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static MultipartFormDataContent Image(string contentType)
    {
        var file = new ByteArrayContent(new byte[64]);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return new MultipartFormDataContent { { file, "file", "widget.img" } };
    }
}
