using WidgetCo.Application.Abstractions.Messaging;

namespace WidgetCo.Application.Products.Commands.UploadProductImage;

/// <summary>POST /api/products/{id}/images (multipart). A plain Stream keeps this free of ASP.NET types.</summary>
public sealed record UploadProductImageCommand(Guid ProductId, string ContentType, long SizeBytes, Stream Content)
    : ICommand<Guid>;
