using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Common.Exceptions;
using WidgetCo.Application.Ports;
using WidgetCo.Application.Products.Dtos;

namespace WidgetCo.Application.Products.Queries.GetProduct;

/// <summary>
/// The API never streams image bytes itself. It hands out read-only SAS URLs that expire after
/// <see cref="ImageUrlLifetime"/>, so clients download straight from Blob Storage (or a CDN in front of it)
/// and the web servers stay free for API traffic. The container itself stays private.
/// </summary>
public sealed class GetProductHandler(IProductReadRepository products, IProductImageUrlSigner signer)
    : IQueryHandler<GetProductQuery, ProductDetailsDto>
{
    public static readonly TimeSpan ImageUrlLifetime = TimeSpan.FromMinutes(15);

    public async Task<ProductDetailsDto> Handle(GetProductQuery query, CancellationToken cancellationToken)
    {
        var data = await products.GetDetailsAsync(query.Id, cancellationToken)
            ?? throw new NotFoundException("Product", query.Id);

        var images = await Task.WhenAll(data.Images.Select(async i => new ProductImageDto(
            i.Id,
            await signer.GetReadUriAsync(i.BlobName, ImageUrlLifetime, cancellationToken),
            i.ContentType,
            i.SizeBytes)));

        return new ProductDetailsDto(data.Id, data.CategoryId, data.CategoryName, data.Name, data.Description,
            data.Specifications, data.Price, data.IsActive, data.Version, images);
    }
}
