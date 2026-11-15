using System.Text.RegularExpressions;
using WidgetCo.Domain.Common;

namespace WidgetCo.Domain.Reviews;

/// <summary>
/// Anonymous product review (forum). By design it has NO user id, e-mail or IP address:
/// the scenario requires anonymity, and data we never store cannot leak (GDPR data minimisation).
/// The fields (rating, title, body, createdUtc, productId) are what marketing needs for later analysis.
/// </summary>
public sealed partial class Review
{
    public const int MinRating = 1;
    public const int MaxRating = 5;
    public const int MaxBodyLength = 2000;
    public const int MaxTitleLength = 120;
    public const int MaxAliasLength = 40;
    public const string AnonymousAlias = "Anonymous";

    private Review(Guid id, Guid productId, int rating, string? title, string body, string alias, DateTimeOffset createdUtc)
    {
        Id = id;
        ProductId = productId;
        Rating = rating;
        Title = title;
        Body = body;
        Alias = alias;
        CreatedUtc = createdUtc;
    }

    public Guid Id { get; }
    public Guid ProductId { get; }
    public int Rating { get; }
    public string? Title { get; }
    public string Body { get; }
    public string Alias { get; }
    public DateTimeOffset CreatedUtc { get; }

    public static Review Create(Guid id, Guid productId, int rating, string? title, string body, string? alias, DateTimeOffset createdUtc)
    {
        if (rating is < MinRating or > MaxRating)
            throw new DomainException($"Rating must be between {MinRating} and {MaxRating}.");

        var cleanTitle = Guard.Optional(title, nameof(Title), MaxTitleLength);
        var cleanBody = Guard.Required(body, nameof(Body), MaxBodyLength);
        var cleanAlias = Guard.Optional(alias, nameof(Alias), MaxAliasLength) ?? AnonymousAlias;

        // Protect anonymity: people sometimes type their own e-mail address into a review.
        foreach (var (field, text) in new[] { (nameof(Title), cleanTitle), (nameof(Body), cleanBody), (nameof(Alias), cleanAlias) })
        {
            if (text is not null && ContainsEmailAddress(text))
                throw new DomainException($"{field} must not contain an e-mail address (reviews are anonymous).");
        }

        return new Review(Guard.NotEmpty(id, nameof(Id)), Guard.NotEmpty(productId, nameof(ProductId)),
            rating, cleanTitle, cleanBody, cleanAlias, createdUtc);
    }

    public static bool ContainsEmailAddress(string text) => EmailRegex().IsMatch(text);

    [GeneratedRegex(@"[A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 250)]
    private static partial Regex EmailRegex();
}
