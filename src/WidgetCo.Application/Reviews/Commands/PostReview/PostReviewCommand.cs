using WidgetCo.Application.Abstractions.Messaging;

namespace WidgetCo.Application.Reviews.Commands.PostReview;

/// <summary>
/// POST /api/products/{productId}/reviews. Anonymous: there is deliberately no user id in this command.
/// Alias is an optional free-text nickname ("Anonymous" when empty).
/// </summary>
public sealed record PostReviewCommand(Guid ProductId, int Rating, string? Title, string Body, string? Alias) : ICommand<Guid>;
