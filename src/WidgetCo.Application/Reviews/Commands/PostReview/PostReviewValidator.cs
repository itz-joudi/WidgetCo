using FluentValidation;
using WidgetCo.Domain.Reviews;

namespace WidgetCo.Application.Reviews.Commands.PostReview;

public sealed class PostReviewValidator : AbstractValidator<PostReviewCommand>
{
    private const string NoEmail = "{PropertyName} must not contain an e-mail address (reviews are anonymous).";

    public PostReviewValidator()
    {
        RuleFor(c => c.ProductId).NotEmpty();
        RuleFor(c => c.Rating).InclusiveBetween(Review.MinRating, Review.MaxRating);

        RuleFor(c => c.Body).NotEmpty().MaximumLength(Review.MaxBodyLength)
            .Must(NotContainEmail).WithMessage(NoEmail);
        RuleFor(c => c.Title).MaximumLength(Review.MaxTitleLength)
            .Must(NotContainEmail).WithMessage(NoEmail);
        RuleFor(c => c.Alias).MaximumLength(Review.MaxAliasLength)
            .Must(NotContainEmail).WithMessage(NoEmail);
    }

    private static bool NotContainEmail(string? text) => text is null || !Review.ContainsEmailAddress(text);
}
