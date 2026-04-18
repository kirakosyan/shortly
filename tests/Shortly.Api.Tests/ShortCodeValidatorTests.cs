using Microsoft.Extensions.Options;
using Shortly.Api.Options;
using Shortly.Api.Services;

namespace Shortly.Api.Tests;

public sealed class ShortCodeValidatorTests
{
    private readonly ShortCodeValidator validator = new(Microsoft.Extensions.Options.Options.Create(new ShortCodeOptions
    {
        Length = 6
    }));

    [Theory]
    [InlineData("Ab12Cd")]
    [InlineData("X9kP2q")]
    [InlineData("AAAAAA")]
    public void IsValid_ReturnsTrue_ForConfiguredAlphanumericCodes(string shortCode)
    {
        Assert.True(validator.IsValid(shortCode));
    }

    [Theory]
    [InlineData("")]
    [InlineData("ABC12")]
    [InlineData("ABC1234")]
    [InlineData("ABC-12")]
    [InlineData("ABC 12")]
    [InlineData("ABC_12")]
    public void IsValid_ReturnsFalse_ForInvalidCodes(string shortCode)
    {
        Assert.False(validator.IsValid(shortCode));
    }
}
