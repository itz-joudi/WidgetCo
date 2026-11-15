using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Common.Models;
using WidgetCo.Application.Ports;
using WidgetCo.Application.Products.Dtos;

namespace WidgetCo.Application.Products.Queries.ListProducts;

public sealed class ListProductsHandler(IProductReadRepository products)
    : IQueryHandler<ListProductsQuery, PagedResult<ProductSummaryDto>>
{
    public Task<PagedResult<ProductSummaryDto>> Handle(ListProductsQuery query, CancellationToken cancellationToken)
        => products.ListAsync(query.CategoryId, query.Page, query.PageSize, cancellationToken);
}
