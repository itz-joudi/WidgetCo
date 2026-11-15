using MediatR;
using WidgetCo.Application.Abstractions.Messaging;

namespace WidgetCo.Application.Products.Commands.UpdateProduct;

/// <summary>
/// PUT /api/products/{id}. <paramref name="Version"/> is the rowversion the client last read (GET product).
/// If someone else saved the product in the meantime, the update is rejected with 409 instead of
/// silently overwriting their change (optimistic concurrency, no locks needed).
/// </summary>
public sealed record UpdateProductCommand(
    Guid Id,
    string Name,
    string? Description,
    IReadOnlyDictionary<string, string>? Specifications,
    decimal Price,
    bool IsActive,
    string Version) : ICommand<Unit>;
