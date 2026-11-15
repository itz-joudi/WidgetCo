using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using WidgetCo.Application.Ports;

namespace WidgetCo.Infrastructure.Storage;

/// <summary>
/// Product image bytes in Azure Blob Storage (hot tier). Also signs short-lived read-only URLs:
/// - locally (Azurite, account key): a normal service SAS;
/// - in Azure (managed identity, no keys): a USER DELEGATION SAS, signed with a key from Microsoft Entra ID.
///   That key is valid for hours, so it is cached instead of requested for every image.
/// </summary>
internal sealed class BlobProductImageStore(BlobServiceClient service, TimeProvider time) : IProductImageStore, IProductImageUrlSigner
{
    private readonly SemaphoreSlim _keyLock = new(1, 1);
    private UserDelegationKey? _delegationKey;

    private BlobContainerClient Container => service.GetBlobContainerClient(StorageNames.ProductImagesContainer);

    public Task UploadAsync(string blobName, Stream content, string contentType, CancellationToken cancellationToken)
        => Container.GetBlobClient(blobName).UploadAsync(content, new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = contentType, CacheControl = "public, max-age=86400" },
            Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All }, // never overwrite an existing image
        }, cancellationToken);

    public Task DeleteAsync(string blobName, CancellationToken cancellationToken)
        => Container.GetBlobClient(blobName).DeleteIfExistsAsync(cancellationToken: cancellationToken);

    public async Task<Uri> GetReadUriAsync(string blobName, TimeSpan lifetime, CancellationToken cancellationToken)
    {
        var blob = Container.GetBlobClient(blobName);
        var now = time.GetUtcNow();
        var sas = new BlobSasBuilder(BlobSasPermissions.Read, now.Add(lifetime))
        {
            BlobContainerName = blob.BlobContainerName,
            BlobName = blob.Name,
            Resource = "b",
            StartsOn = now.AddMinutes(-5), // tolerate small clock differences between client and Azure
            Protocol = blob.Uri.Scheme == Uri.UriSchemeHttps ? SasProtocol.Https : SasProtocol.HttpsAndHttp,
        };

        if (blob.CanGenerateSasUri)
            return blob.GenerateSasUri(sas);

        var key = await GetDelegationKeyAsync(now, cancellationToken);
        return new BlobUriBuilder(blob.Uri) { Sas = sas.ToSasQueryParameters(key, service.AccountName) }.ToUri();
    }

    private async Task<UserDelegationKey> GetDelegationKeyAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        await _keyLock.WaitAsync(cancellationToken);
        try
        {
            if (_delegationKey is null || _delegationKey.SignedExpiresOn < now.AddHours(1))
                _delegationKey = (await service.GetUserDelegationKeyAsync(now.AddMinutes(-5), now.AddHours(6), cancellationToken)).Value;
            return _delegationKey;
        }
        finally
        {
            _keyLock.Release();
        }
    }
}
