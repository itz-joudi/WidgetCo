using WidgetCo.Application.Abstractions.Messaging;

namespace WidgetCo.Application.Products.Commands.CreateProduct;

/// <summary>POST /api/products. Returns the new product id.</summary>
public sealed record CreateProductCommand(
    int CategoryId,
    string Name,
    string? Description,
    IReadOnlyDictionary<string, string>? Specifications,
    decimal Price) : ICommand<Guid>;
