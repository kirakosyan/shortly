using Microsoft.EntityFrameworkCore;
using Shortly.Api.Contracts;
using Shortly.Api.Data;
using Shortly.Api.Models;

namespace Shortly.Api.Services;

public sealed class DomainService(ShortlyDbContext dbContext)
{
    public async Task<IReadOnlyList<DomainResponse>> GetActiveAsync(CancellationToken cancellationToken = default)
    {
        var domains = await dbContext.Domains
            .AsNoTracking()
            .Where(domain => domain.DeletedAtUtc == null)
            .OrderBy(domain => domain.SortOrder)
            .ThenBy(domain => domain.Host)
            .Select(domain => new
            {
                domain.Id,
                domain.Host
            })
            .ToListAsync(cancellationToken);

        if (domains.Count == 0)
        {
            return [];
        }

        var defaultDomainId = domains[0].Id;

        return domains
            .Select(domain => new DomainResponse(domain.Id, domain.Host, domain.Id == defaultDomainId))
            .ToList();
    }

    public async Task<DomainMutationResult> CreateAsync(CreateDomainRequest request, CancellationToken cancellationToken = default)
    {
        if (!ShortLinkNormalizer.TryNormalizeDomain(request.Domain, out var normalizedDomain))
        {
            return DomainMutationResult.Validation(
                "domain",
                "The domain field must contain a host or host:port value without a scheme.");
        }

        var existingActive = await dbContext.Domains
            .SingleOrDefaultAsync(
                domain => domain.Host == normalizedDomain && domain.DeletedAtUtc == null,
                cancellationToken);

        if (existingActive is not null)
        {
            return DomainMutationResult.Conflict(
                "domain",
                $"The domain '{normalizedDomain}' already exists.");
        }

        var existingDeleted = await dbContext.Domains
            .SingleOrDefaultAsync(
                domain => domain.Host == normalizedDomain && domain.DeletedAtUtc != null,
                cancellationToken);

        if (existingDeleted is not null)
        {
            existingDeleted.DeletedAtUtc = null;
            existingDeleted.SortOrder = await GetNextSortOrderAsync(cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);

            return DomainMutationResult.Success(existingDeleted);
        }

        var entity = new DomainEntity
        {
            Id = Guid.NewGuid(),
            Host = normalizedDomain,
            SortOrder = await GetNextSortOrderAsync(cancellationToken),
            CreatedAtUtc = DateTimeOffset.UtcNow,
            DeletedAtUtc = null
        };

        dbContext.Domains.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return DomainMutationResult.Success(entity);
    }

    public async Task<DomainMutationResult> UpdateAsync(
        Guid id,
        UpdateDomainRequest request,
        CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.Domains
            .SingleOrDefaultAsync(domain => domain.Id == id && domain.DeletedAtUtc == null, cancellationToken);

        if (entity is null)
        {
            return DomainMutationResult.NotFound();
        }

        if (!ShortLinkNormalizer.TryNormalizeDomain(request.Domain, out var normalizedDomain))
        {
            return DomainMutationResult.Validation(
                "domain",
                "The domain field must contain a host or host:port value without a scheme.");
        }

        var conflictingDomain = await dbContext.Domains
            .AnyAsync(
                domain => domain.Id != id &&
                          domain.Host == normalizedDomain &&
                          domain.DeletedAtUtc == null,
                cancellationToken);

        if (conflictingDomain)
        {
            return DomainMutationResult.Conflict(
                "domain",
                $"The domain '{normalizedDomain}' already exists.");
        }

        entity.Host = normalizedDomain;
        await dbContext.SaveChangesAsync(cancellationToken);

        return DomainMutationResult.Success(entity);
    }

    public async Task<DomainDeleteResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.Domains
            .SingleOrDefaultAsync(domain => domain.Id == id && domain.DeletedAtUtc == null, cancellationToken);

        if (entity is null)
        {
            return DomainDeleteResult.NotFound();
        }

        var hasActiveShortUrls = await dbContext.ShortUrls
            .AnyAsync(
                shortUrl => shortUrl.DomainId == id && shortUrl.DeletedAtUtc == null,
                cancellationToken);

        if (hasActiveShortUrls)
        {
            return DomainDeleteResult.Conflict(
                $"The domain '{entity.Host}' cannot be removed while active short URLs still reference it. Delete or reassign those short URLs first.");
        }

        entity.DeletedAtUtc = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        return DomainDeleteResult.Deleted();
    }

    public DomainResponse ToResponse(DomainEntity entity, bool isDefault)
    {
        return new DomainResponse(entity.Id, entity.Host, isDefault);
    }

    private async Task<int> GetNextSortOrderAsync(CancellationToken cancellationToken)
    {
        var nextSortOrder = await dbContext.Domains
            .Select(domain => (int?)domain.SortOrder)
            .MaxAsync(cancellationToken);

        return (nextSortOrder ?? -1) + 1;
    }
}

public enum DomainMutationStatus
{
    Succeeded,
    ValidationError,
    Conflict,
    NotFound
}

public sealed record DomainMutationResult(
    DomainMutationStatus Status,
    DomainEntity? Entity = null,
    string? ErrorField = null,
    string? ErrorMessage = null)
{
    public static DomainMutationResult Success(DomainEntity entity) =>
        new(DomainMutationStatus.Succeeded, entity);

    public static DomainMutationResult Validation(string field, string message) =>
        new(DomainMutationStatus.ValidationError, null, field, message);

    public static DomainMutationResult Conflict(string field, string message) =>
        new(DomainMutationStatus.Conflict, null, field, message);

    public static DomainMutationResult NotFound() =>
        new(DomainMutationStatus.NotFound);
}

public enum DomainDeleteStatus
{
    Deleted,
    NotFound,
    HasActiveShortUrls
}

public sealed record DomainDeleteResult(DomainDeleteStatus Status, string? ErrorMessage = null)
{
    public static DomainDeleteResult Deleted() => new(DomainDeleteStatus.Deleted);

    public static DomainDeleteResult NotFound() => new(DomainDeleteStatus.NotFound);

    public static DomainDeleteResult Conflict(string message) =>
        new(DomainDeleteStatus.HasActiveShortUrls, message);
}
