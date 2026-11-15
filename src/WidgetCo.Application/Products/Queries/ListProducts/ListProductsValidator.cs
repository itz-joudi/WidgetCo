using FluentValidation;
using WidgetCo.Application.Common.Models;
using WidgetCo.Application.Products.Dtos;

namespace WidgetCo.Application.Products.Queries.ListProducts;

public sealed class ListProductsValidator : AbstractValidator<ListProductsQuery>
{
    public ListProductsValidator()
    {
        RuleFor(q => q.CategoryId).GreaterThan(0).When(q => q.CategoryId is not null);
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, PagedResult<ProductSummaryDto>.MaxPageSize);
    }
}
