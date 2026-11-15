namespace WidgetCo.Application.Common.Models;

/// <summary>Offset paging, used for SQL (page/pageSize with OFFSET/FETCH). Page size is capped at 50.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public const int MaxPageSize = 50;
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

/// <summary>
/// Continuation-token paging, used for Cosmos DB. Unlike OFFSET, a continuation token lets Cosmos resume
/// exactly where the previous page stopped, so every page costs about the same RUs.
/// </summary>
public sealed record TokenPage<T>(IReadOnlyList<T> Items, string? ContinuationToken)
{
    public const int MaxPageSize = 50;
}
