using FluentValidation;
using WidgetCo.Application.Common.Models;
using WidgetCo.Application.Reviews.Dtos;

namespace WidgetCo.Application.Reviews.Queries.GetProductReviews;

public sealed class GetProductReviewsValidator : AbstractValidator<GetProductReviewsQuery>
{
    public GetProductReviewsValidator()
    {
        RuleFor(q => q.ProductId).NotEmpty();
        RuleFor(q => q.PageSize).InclusiveBetween(1, TokenPage<ReviewDto>.MaxPageSize);
    }
}
