using Microsoft.Extensions.Options;
using Shortly.Api.Options;

namespace Shortly.Api.Services;

public sealed class ShortCodeValidator(IOptions<ShortCodeOptions> shortCodeOptions)
{
    public const int MinStoredLength = 1;
    public const int MaxStoredLength = 32;

    public bool IsValidForLookup(string? shortCode)
    {
        if (string.IsNullOrWhiteSpace(shortCode))
        {
            return false;
        }

        if (shortCode.Length < MinStoredLength || shortCode.Length > MaxStoredLength)
        {
            return false;
        }

        return shortCode.All(char.IsAsciiLetterOrDigit);
    }

    public bool IsValidForGeneration(string? shortCode)
    {
        if (string.IsNullOrWhiteSpace(shortCode))
        {
            return false;
        }

        if (shortCode.Length != shortCodeOptions.Value.Length)
        {
            return false;
        }

        return shortCode.All(char.IsAsciiLetterOrDigit);
    }
}
