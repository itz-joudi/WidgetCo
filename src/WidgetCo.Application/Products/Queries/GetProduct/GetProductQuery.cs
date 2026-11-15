using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Products.Dtos;

namespace WidgetCo.Application.Products.Queries.GetProduct;

/// <summary>GET /api/products/{id}: product details plus short-lived image URLs.</summary>
public sealed record GetProductQuery(Guid Id) : IQuery<ProductDetailsDto>;
