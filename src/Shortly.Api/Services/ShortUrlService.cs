using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shortly.Api.Contracts;
using Shortly.Api.Data;
using Shortly.Api.Models;
using Shortly.Api.Options;
using Shortly.Api.Security;

namespace Shortly.Api.Services;

public sealed class ShortUrlService(
    ShortlyDbContext dbContext,
    ShortCodeGenerator shortCodeGenerator,
    ShortCodeValidator shortCodeValidator,
    IOptions<ShortCodeOptions> shortCodeOptions,
    IOptions<ShortLinkOptions> shortLinkOptions,
    CurrentUserAccessor currentUserAccessor)
{
    public async Task<CreateShortUrlResult> CreateAsync(
        CreateShortUrlRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!ShortLinkNormalizer.TryNormalizeUrl(request.Url, out var normalizedUrl))
        {
            return CreateShortUrlResult.Validation(
                "url",
                "The url field must contain a valid absolute HTTP or HTTPS URL.");
        }

        if (!ShortLinkNormalizer.TryNormalizeDomain(request.Domain, out var normalizedDomain))
        {
            return CreateShortUrlResult.Validation(
                "domain",
                "The domain field must contain a configured host or host:port value without a scheme.");
        }

        var domain = await dbContext.Domains
            .SingleOrDefaultAsync(
                entry => entry.Host == normalizedDomain && entry.DeletedAtUtc == null,
                cancellationToken);

        if (domain is null)
        {
            return CreateShortUrlResult.Validation(
                "domain",
                $"The domain '{normalizedDomain}' is not present in the predefined domains list.");
        }

        var urlHash = ComputeSha256(normalizedUrl);
        var currentUser = currentUserAccessor.GetRequired();

        var existing = await dbContext.ShortUrls
            .AsNoTracking()
            .Include(shortUrl => shortUrl.Domain)
            .SingleOrDefaultAsync(shortUrl =>
                shortUrl.DomainId == domain.Id &&
                shortUrl.OriginalUrlHash == urlHash &&
                shortUrl.OriginalUrl == normalizedUrl &&
                shortUrl.DeletedAtUtc == null,
                cancellationToken);

        if (existing is not null)
        {
            return CreateShortUrlResult.Reused(existing);
        }

        for (var attempt = 0; attempt < shortCodeOptions.Value.MaxGenerationAttempts; attempt++)
        {
            var shortCode = shortCodeGenerator.Generate(shortCodeOptions.Value.Length);
            var entity = new ShortUrlEntity
            {
                Id = Guid.NewGuid(),
                DomainId = domain.Id,
                Domain = domain,
                OriginalUrl = normalizedUrl,
                OriginalUrlHash = urlHash,
                ShortCode = shortCode,
                CreatedByObjectId = currentUser.ObjectId,
                CreatedByDisplayName = currentUser.DisplayName,
                CreatedByEmail = currentUser.Email,
                CreatedAtUtc = DateTimeOffset.UtcNow
            };

            dbContext.ShortUrls.Add(entity);

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                return CreateShortUrlResult.Created(entity);
            }
            catch (DbUpdateException)
            {
                dbContext.Entry(entity).State = EntityState.Detached;
            }
        }

        return CreateShortUrlResult.Conflict(
            "Unable to generate a unique short code within the configured retry limit.");
    }

    public async Task<ShortUrlEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await dbContext.ShortUrls
            .AsNoTracking()
            .Include(shortUrl => shortUrl.Domain)
            .SingleOrDefaultAsync(shortUrl => shortUrl.Id == id && shortUrl.DeletedAtUtc == null, cancellationToken);
    }

    public async Task<string?> ResolveAsync(
        string shortCode,
        string? remoteIp,
        string? userAgent,
        string? referrer,
        string? acceptLanguage,
        CancellationToken cancellationToken = default)
    {
        if (!shortCodeValidator.IsValidForLookup(shortCode))
        {
            return null;
        }

        var entity = await dbContext.ShortUrls
            .AsNoTracking()
            .SingleOrDefaultAsync(shortUrl => shortUrl.ShortCode == shortCode && shortUrl.DeletedAtUtc == null, cancellationToken);

        if (entity is null)
        {
            return null;
        }

        var visitMetadata = VisitMetadataParser.Capture(remoteIp, userAgent, referrer, acceptLanguage);

        dbContext.UrlVisits.Add(new UrlVisitEntity
        {
            Id = Guid.NewGuid(),
            ShortUrlId = entity.Id,
            VisitedAtUtc = DateTimeOffset.UtcNow,
            RemoteIp = visitMetadata.RemoteIp,
            UserAgent = visitMetadata.UserAgent,
            Referrer = visitMetadata.Referrer,
            AcceptLanguage = visitMetadata.AcceptLanguage,
            DeviceType = visitMetadata.DeviceType,
            BrowserName = visitMetadata.BrowserName,
            BrowserVersion = visitMetadata.BrowserVersion,
            OperatingSystem = visitMetadata.OperatingSystem,
            IsBot = visitMetadata.IsBot
        });

        await dbContext.SaveChangesAsync(cancellationToken);
        return entity.OriginalUrl;
    }

    public async Task<ShortUrlDetailsResponse?> GetDetailsAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var shortUrl = await dbContext.ShortUrls
            .AsNoTracking()
            .Include(entity => entity.Domain)
            .SingleOrDefaultAsync(entity => entity.Id == id && entity.DeletedAtUtc == null, cancellationToken);

        if (shortUrl is null)
        {
            return null;
        }

        var visitEntities = await dbContext.UrlVisits
            .AsNoTracking()
            .Where(visit => visit.ShortUrlId == id)
            .OrderByDescending(visit => visit.VisitedAtUtc)
            .ToListAsync(cancellationToken);

        var visits = visitEntities
            .Select(visit => new ShortUrlVisitResponse(
                visit.Id,
                visit.VisitedAtUtc,
                visit.RemoteIp,
                visit.DeviceType,
                visit.BrowserName,
                visit.BrowserVersion,
                visit.OperatingSystem,
                visit.AcceptLanguage,
                visit.Referrer,
                VisitMetadataParser.ReadReferrerHost(visit.Referrer),
                visit.UserAgent,
                visit.IsBot))
            .ToList();

        var totalClicks = visits.Count;
        var uniqueVisitors = visits
            .Where(visit => !string.IsNullOrWhiteSpace(visit.RemoteIp))
            .Select(visit => visit.RemoteIp!)
            .Distinct(StringComparer.Ordinal)
            .Count();

        return new ShortUrlDetailsResponse(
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
            totalClicks,
            uniqueVisitors,
            visits.FirstOrDefault()?.VisitedAtUtc,
            visits);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.ShortUrls
            .SingleOrDefaultAsync(shortUrl => shortUrl.Id == id && shortUrl.DeletedAtUtc == null, cancellationToken);

        if (entity is null)
        {
            return false;
        }

        await dbContext.UrlVisits
            .Where(visit => visit.ShortUrlId == id)
            .ExecuteDeleteAsync(cancellationToken);

        entity.DeletedAtUtc = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public ShortUrlResponse ToResponse(ShortUrlEntity entity, bool wasReused)
    {
        var shortUrl = ShortLinkNormalizer.BuildPublicShortUrl(
            shortLinkOptions.Value.Scheme,
            entity.Domain.Host,
            entity.ShortCode);

        return new ShortUrlResponse(
            entity.Id,
            entity.ShortCode,
            shortUrl,
            entity.Domain.Host,
            entity.OriginalUrl,
            wasReused,
            entity.CreatedAtUtc);
    }

    private static string ComputeSha256(string value)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(hash);
    }
}

public enum CreateShortUrlStatus
{
    Created,
    Reused,
    ValidationError,
    CollisionFailure
}

public sealed record CreateShortUrlResult(
    CreateShortUrlStatus Status,
    ShortUrlEntity? Entity = null,
    string? ErrorField = null,
    string? ErrorMessage = null)
{
    public static CreateShortUrlResult Created(ShortUrlEntity entity) =>
        new(CreateShortUrlStatus.Created, entity);

    public static CreateShortUrlResult Reused(ShortUrlEntity entity) =>
        new(CreateShortUrlStatus.Reused, entity);

    public static CreateShortUrlResult Validation(string field, string message) =>
        new(CreateShortUrlStatus.ValidationError, null, field, message);

    public static CreateShortUrlResult Conflict(string message) =>
        new(CreateShortUrlStatus.CollisionFailure, null, null, message);
}
