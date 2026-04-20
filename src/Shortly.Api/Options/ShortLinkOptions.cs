using System.ComponentModel.DataAnnotations;

namespace Shortly.Api.Options;

public sealed class ShortLinkOptions
{
    public const string SectionName = "ShortLink";

    [RegularExpression("^https?$")]
    public string Scheme { get; init; } = "https";
}
