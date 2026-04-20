namespace Shortly.Api.Contracts;

public sealed record ShortUrlSearchResponse(
    IReadOnlyList<ShortUrlSearchItemResponse> Items,
    int TotalCount,
    int PageNumber,
    int PageSize,
    int TotalPages);
