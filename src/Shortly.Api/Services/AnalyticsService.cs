using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shortly.Api.Contracts;
using Shortly.Api.Data;
using Shortly.Api.Options;

namespace Shortly.Api.Services;

public sealed class AnalyticsService(
    ShortlyDbContext dbContext,
    IOptions<ShortLinkOptions> shortLinkOptions)
{
    public async Task<ShortUrlSearchResponse> SearchAsync(
        string? query,
        string? domain,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toExclusiveUtc,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var normalizedQuery = query?.Trim();
        var links = CreateBaseShortUrlQuery(domain, fromUtc, toExclusiveUtc);

        if (!string.IsNullOrWhiteSpace(normalizedQuery))
        {
            var loweredQuery = normalizedQuery.ToLowerInvariant();

            links = links.Where(shortUrl =>
                shortUrl.ShortCode.ToLower().Contains(loweredQuery) ||
                shortUrl.OriginalUrl.Contains(normalizedQuery) ||
                shortUrl.Domain.Host.Contains(normalizedQuery) ||
                (shortUrl.CreatedByDisplayName != null && shortUrl.CreatedByDisplayName.Contains(normalizedQuery)) ||
                (shortUrl.CreatedByEmail != null && shortUrl.CreatedByEmail.Contains(normalizedQuery)));
        }

        var totalCount = await links.CountAsync(cancellationToken);
        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)pageSize);
        var effectivePageNumber = totalPages == 0
            ? 1
            : Math.Min(pageNumber, totalPages);
        var skip = (effectivePageNumber - 1) * pageSize;

        var visitQuery = CreateVisitQuery(domain, fromUtc, toExclusiveUtc);

        var items = await links
            .OrderByDescending(shortUrl => shortUrl.CreatedAtUtc)
            .Skip(skip)
            .Take(pageSize)
            .Select(shortUrl => new ShortUrlSearchItemResponse(
                shortUrl.Id,
                shortUrl.ShortCode,
                ShortLinkNormalizer.BuildPublicShortUrl(
                    shortLinkOptions.Value.Scheme,
                    shortUrl.Domain.Host,
                    shortUrl.ShortCode),
                shortUrl.Domain.Host,
                shortUrl.OriginalUrl,
                shortUrl.CreatedAtUtc,
                shortUrl.CreatedByDisplayName ?? "Unknown user",
                shortUrl.CreatedByEmail ?? string.Empty,
                visitQuery.Count(visit => visit.ShortUrlId == shortUrl.Id),
                visitQuery
                    .Where(visit => visit.ShortUrlId == shortUrl.Id && visit.RemoteIp != null)
                    .Select(visit => visit.RemoteIp!)
                    .Distinct()
                    .Count(),
                visitQuery
                    .Where(visit => visit.ShortUrlId == shortUrl.Id)
                    .Max(visit => (DateTimeOffset?)visit.VisitedAtUtc)))
            .ToListAsync(cancellationToken);

        return new ShortUrlSearchResponse(items, totalCount, effectivePageNumber, pageSize, totalPages);
    }

    public async Task<DashboardResponse> GetDashboardAsync(
        string? domain,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toExclusiveUtc,
        CancellationToken cancellationToken = default)
    {
        var links = CreateBaseShortUrlQuery(domain, fromUtc, toExclusiveUtc);
        var visits = CreateVisitQuery(domain, fromUtc, toExclusiveUtc);

        var totalLinksCreated = await links.CountAsync(cancellationToken);
        var totalClicks = await visits.CountAsync(cancellationToken);
        var uniqueVisitors = await visits
            .Where(visit => visit.RemoteIp != null)
            .Select(visit => visit.RemoteIp!)
            .Distinct()
            .CountAsync(cancellationToken);

        var lastVisitAtUtc = await visits
            .MaxAsync(visit => (DateTimeOffset?)visit.VisitedAtUtc, cancellationToken);

        var topDomainRows = await links
            .GroupBy(shortUrl => shortUrl.Domain.Host)
            .Select(group => new
            {
                Label = group.Key,
                Count = group.Count()
            })
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Label)
            .Take(5)
            .ToListAsync(cancellationToken);

        var topCreatorRows = await links
            .GroupBy(shortUrl => new
            {
                DisplayName = shortUrl.CreatedByDisplayName ?? "Unknown user",
                Email = shortUrl.CreatedByEmail ?? string.Empty
            })
            .Select(group => new
            {
                group.Key.DisplayName,
                group.Key.Email,
                Count = group.Count()
            })
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.DisplayName)
            .ThenBy(item => item.Email)
            .Take(5)
            .ToListAsync(cancellationToken);

        var topDomains = topDomainRows
            .Select(item => new DashboardBreakdownItemResponse(item.Label, item.Count))
            .ToList();

        var topCreators = topCreatorRows
            .Select(item => new DashboardBreakdownItemResponse(
                string.IsNullOrWhiteSpace(item.Email)
                    ? item.DisplayName
                    : $"{item.DisplayName} ({item.Email})",
                item.Count))
            .ToList();

        return new DashboardResponse(
            totalLinksCreated,
            totalClicks,
            uniqueVisitors,
            lastVisitAtUtc,
            topDomains,
            topCreators);
    }

    private IQueryable<Models.ShortUrlEntity> CreateBaseShortUrlQuery(
        string? domain,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toExclusiveUtc)
    {
        var query = dbContext.ShortUrls
            .AsNoTracking()
            .Where(shortUrl => shortUrl.DeletedAtUtc == null);

        if (!string.IsNullOrWhiteSpace(domain))
        {
            query = query.Where(shortUrl => shortUrl.Domain.Host == domain);
        }

        if (fromUtc is not null)
        {
            query = query.Where(shortUrl => shortUrl.CreatedAtUtc >= fromUtc.Value);
        }

        if (toExclusiveUtc is not null)
        {
            query = query.Where(shortUrl => shortUrl.CreatedAtUtc < toExclusiveUtc.Value);
        }

        return query;
    }

    private IQueryable<Models.UrlVisitEntity> CreateVisitQuery(
        string? domain,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toExclusiveUtc)
    {
        var query = dbContext.UrlVisits
            .AsNoTracking()
            .Where(visit => visit.ShortUrl.DeletedAtUtc == null);

        if (!string.IsNullOrWhiteSpace(domain))
        {
            query = query.Where(visit => visit.ShortUrl.Domain.Host == domain);
        }

        if (fromUtc is not null)
        {
            query = query.Where(visit => visit.VisitedAtUtc >= fromUtc.Value);
        }

        if (toExclusiveUtc is not null)
        {
            query = query.Where(visit => visit.VisitedAtUtc < toExclusiveUtc.Value);
        }

        return query;
    }
}
