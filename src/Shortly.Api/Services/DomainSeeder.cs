using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shortly.Api.Data;
using Shortly.Api.Models;
using Shortly.Api.Options;

namespace Shortly.Api.Services;

public sealed class DomainSeeder(
    ShortlyDbContext dbContext,
    IOptions<PredefinedDomainsOptions> predefinedDomainsOptions,
    ILogger<DomainSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await dbContext.Domains.AnyAsync(cancellationToken))
        {
            logger.LogDebug(
                "Skipping predefined domain seed because the Domains table already holds rows; the database is the source of truth.");
            return;
        }

        var configuredItems = predefinedDomainsOptions.Value.Items;
        if (configuredItems.Count == 0)
        {
            logger.LogInformation(
                "No predefined domains configured and the Domains table is empty. Portal users must add at least one domain before creating short URLs.");
            return;
        }

        var normalizedDomains = configuredItems
            .Select(NormalizeConfiguredDomain)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var now = DateTimeOffset.UtcNow;

        for (var index = 0; index < normalizedDomains.Count; index++)
        {
            var host = normalizedDomains[index];

            dbContext.Domains.Add(new DomainEntity
            {
                Id = Guid.NewGuid(),
                Host = host,
                SortOrder = index,
                CreatedAtUtc = now,
                DeletedAtUtc = null
            });
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Seeded {Count} predefined domain(s) into an empty database. Future changes must go through the portal.",
            normalizedDomains.Count);
    }

    private static string NormalizeConfiguredDomain(string input)
    {
        if (!ShortLinkNormalizer.TryNormalizeDomain(input, out var normalizedDomain))
        {
            throw new InvalidOperationException(
                $"Configured predefined domain '{input}' is invalid. Use host or host:port without scheme.");
        }

        return normalizedDomain;
    }
}
