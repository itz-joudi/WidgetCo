using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Common.Models;
using WidgetCo.Application.Products.Dtos;

namespace WidgetCo.Application.Products.Queries.ListProducts;

/// <summary>GET /api/products?categoryId=&amp;page=&amp;pageSize=. Paging is mandatory (max 50 per page).</summary>
public sealed record ListProductsQuery(int? CategoryId = null, int Page = 1, int PageSize = 20)
    : IQuery<PagedResult<ProductSummaryDto>>;
