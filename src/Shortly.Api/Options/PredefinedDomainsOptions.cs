using System.ComponentModel.DataAnnotations;

namespace Shortly.Api.Options;

public sealed class PredefinedDomainsOptions
{
    public const string SectionName = "PredefinedDomains";

    [Required]
    public List<string> Items { get; init; } = [];
}
