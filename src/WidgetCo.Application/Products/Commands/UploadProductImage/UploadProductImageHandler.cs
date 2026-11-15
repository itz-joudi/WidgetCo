using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Common;
using WidgetCo.Application.Common.Exceptions;
using WidgetCo.Application.Ports;

namespace WidgetCo.Application.Products.Commands.UploadProductImage;

/// <summary>
/// Writes to TWO stores (Blob for bytes, SQL for metadata) without a distributed transaction:
/// 1. check domain rules first (e.g. max images), so we never upload a blob we cannot register;
/// 2. upload the blob;
/// 3. save the metadata in SQL; if that fails, DELETE the blob again (compensating action) so no
///    orphaned blobs are left behind.
/// Blob name = {productId}/{imageId}{ext}. Both ids are random GUIDs, so names are spread over the whole
/// key range (Blob Storage partitions by name range), and all images of one product share a prefix.
/// </summary>
public sealed class UploadProductImageHandler(
    IProductWriteRepository products,
    IProductImageStore images,
    TimeProvider time) : ICommandHandler<UploadProductImageCommand, Guid>
{
    public async Task<Guid> Handle(UploadProductImageCommand command, CancellationToken cancellationToken)
    {
        var product = await products.GetAsync(command.ProductId, cancellationToken)
            ?? throw new NotFoundException("Product", command.ProductId);

        var imageId = Ids.NewImageId();
        var blobName = $"{product.Id}/{imageId}{ImageContentTypes.ExtensionFor(command.ContentType)}";

        product.AddImage(imageId, blobName, command.ContentType, command.SizeBytes, time.GetUtcNow());

        await images.UploadAsync(blobName, command.Content, command.ContentType, cancellationToken);
        try
        {
            await products.UpdateAsync(product, expectedVersion: null, cancellationToken);
        }
        catch
        {
            // Compensate. CancellationToken.None: the clean-up must run even if the request was cancelled.
            await images.DeleteAsync(blobName, CancellationToken.None);
            throw;
        }

        return imageId;
    }
}
