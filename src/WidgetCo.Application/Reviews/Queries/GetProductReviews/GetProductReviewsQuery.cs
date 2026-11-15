using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Common.Models;
using WidgetCo.Application.Reviews.Dtos;

namespace WidgetCo.Application.Reviews.Queries.GetProductReviews;

/// <summary>GET /api/products/{productId}/reviews?continuationToken=. Single-partition query (pk /productId).</summary>
public sealed record GetProductReviewsQuery(Guid ProductId, string? ContinuationToken = null, int PageSize = 20)
    : IQuery<TokenPage<ReviewDto>>;
