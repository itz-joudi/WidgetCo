namespace WidgetCo.Application.Reviews.Dtos;

public sealed record ReviewDto(Guid Id, Guid ProductId, int Rating, string? Title, string Body, string Alias, DateTimeOffset CreatedUtc);
