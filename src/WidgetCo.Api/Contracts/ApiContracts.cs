namespace WidgetCo.Api.Contracts;

// HTTP request/response bodies that are not 1:1 a command. Used when part of the input comes from the
// route (e.g. the product id), so the client cannot send a different id in the body than in the URL.

public sealed record CreatedResponse(Guid Id);

public sealed record UpdateProductRequest(
    string Name,
    string? Description,
    IReadOnlyDictionary<string, string>? Specifications,
    decimal Price,
    bool IsActive,
    string Version);

public sealed record PostReviewRequest(int Rating, string? Title, string Body, string? Alias);

public static class RouteNames
{
    public const string GetOrder = nameof(GetOrder);
    public const string GetProduct = nameof(GetProduct);
    public const string GetProductReviews = nameof(GetProductReviews);
    public const string GetUser = nameof(GetUser);
}
