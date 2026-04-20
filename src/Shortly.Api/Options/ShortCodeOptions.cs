using System.ComponentModel.DataAnnotations;

namespace Shortly.Api.Options;

public sealed class ShortCodeOptions
{
    public const string SectionName = "ShortCode";

    [Range(4, 32)]
    public int Length { get; init; } = 6;

    [Range(1, 512)]
    public int MaxGenerationAttempts { get; init; } = 32;
}
