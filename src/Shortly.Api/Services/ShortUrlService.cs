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

        dbContext.UrlVisits.Add(new UrlVisitEntity
        {
            Id = Guid.NewGuid(),
            ShortUrlId = entity.Id,
            VisitedAtUtc = DateTimeOffset.UtcNow,
            RemoteIp = TrimToLength(remoteIp, 64),
            UserAgent = TrimToLength(userAgent, 512),
            Referrer = TrimToLength(referrer, 2048)
        });

        await dbContext.SaveChangesAsync(cancellationToken);
        return entity.OriginalUrl;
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

    private static string? TrimToLength(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Length <= maxLength ? value : value[..maxLength];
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
