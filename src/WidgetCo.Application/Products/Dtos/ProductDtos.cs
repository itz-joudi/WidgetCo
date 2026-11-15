namespace WidgetCo.Application.Products.Dtos;

/// <summary>
/// Listing row. Contains exactly the columns of the covering index
/// IX_Products_CategoryId_IsActive (INCLUDE Name, Price), so the listing never touches the base table.
/// </summary>
public sealed record ProductSummaryDto(Guid Id, int CategoryId, string Name, decimal Price);

public sealed record ProductDetailsDto(
    Guid Id,
    int CategoryId,
    string CategoryName,
    string Name,
    string? Description,
    IReadOnlyDictionary<string, string> Specifications,
    decimal Price,
    bool IsActive,
    string Version,
    IReadOnlyList<ProductImageDto> Images);

/// <summary>Url is a short-lived, read-only SAS link: the client downloads the image straight from Blob Storage.</summary>
public sealed record ProductImageDto(Guid Id, Uri Url, string ContentType, long SizeBytes);

/// <summary>What the read repository returns; the query handler turns blob names into SAS URLs.</summary>
public sealed record ProductDetailsData(
    Guid Id,
    int CategoryId,
    string CategoryName,
    string Name,
    string? Description,
    IReadOnlyDictionary<string, string> Specifications,
    decimal Price,
    bool IsActive,
    string Version,
    IReadOnlyList<ProductImageData> Images);

public sealed record ProductImageData(Guid Id, string BlobName, string ContentType, long SizeBytes);
