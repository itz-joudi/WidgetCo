using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Common.Models;
using WidgetCo.Application.Ports;
using WidgetCo.Application.Reviews.Dtos;

namespace WidgetCo.Application.Reviews.Queries.GetProductReviews;

public sealed class GetProductReviewsHandler(IReviewReadRepository reviews)
    : IQueryHandler<GetProductReviewsQuery, TokenPage<ReviewDto>>
{
    public Task<TokenPage<ReviewDto>> Handle(GetProductReviewsQuery query, CancellationToken cancellationToken)
        => reviews.ListByProductAsync(query.ProductId, query.ContinuationToken, query.PageSize, cancellationToken);
}
