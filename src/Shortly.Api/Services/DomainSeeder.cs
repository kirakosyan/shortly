using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shortly.Api.Data;
using Shortly.Api.Models;
using Shortly.Api.Options;

namespace Shortly.Api.Services;

public sealed class DomainSeeder(
    ShortlyDbContext dbContext,
    IOptions<PredefinedDomainsOptions> predefinedDomainsOptions)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await dbContext.Domains.AnyAsync(cancellationToken))
        {
            return;
        }

        var normalizedDomains = predefinedDomainsOptions.Value.Items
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
