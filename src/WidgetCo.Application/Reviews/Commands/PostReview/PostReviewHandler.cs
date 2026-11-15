using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Common;
using WidgetCo.Application.Common.Exceptions;
using WidgetCo.Application.Ports;
using WidgetCo.Domain.Reviews;

namespace WidgetCo.Application.Reviews.Commands.PostReview;

/// <summary>
/// Reviews are written directly (not via a queue): writes are low volume, a single small document,
/// and the poster wants to see the review right away. Only orders are the peak-hour bottleneck.
/// </summary>
public sealed class PostReviewHandler(IProductReadRepository products, IReviewWriteRepository reviews, TimeProvider time)
    : ICommandHandler<PostReviewCommand, Guid>
{
    public async Task<Guid> Handle(PostReviewCommand command, CancellationToken cancellationToken)
    {
        if (!await products.ExistsAsync(command.ProductId, cancellationToken))
            throw new NotFoundException("Product", command.ProductId);

        var review = Review.Create(Ids.NewReviewId(), command.ProductId, command.Rating, command.Title,
            command.Body, command.Alias, time.GetUtcNow());

        await reviews.AddAsync(review, cancellationToken);
        return review.Id;
    }
}
