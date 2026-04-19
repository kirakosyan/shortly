namespace Shortly.Api.Contracts;

public sealed record DashboardResponse(
    int TotalLinksCreated,
    int TotalClicks,
    int UniqueVisitors,
    DateTimeOffset? LastVisitedAtUtc,
    IReadOnlyList<DashboardBreakdownItemResponse> TopDomains,
    IReadOnlyList<DashboardBreakdownItemResponse> TopCreators);
