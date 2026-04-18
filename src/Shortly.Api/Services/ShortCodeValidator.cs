using Microsoft.Extensions.Options;
using Shortly.Api.Options;

namespace Shortly.Api.Services;

public sealed class ShortCodeValidator(IOptions<ShortCodeOptions> shortCodeOptions)
{
    public bool IsValid(string? shortCode)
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
