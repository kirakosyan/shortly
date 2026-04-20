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
    public void IsValidForGeneration_ReturnsTrue_ForConfiguredAlphanumericCodes(string shortCode)
    {
        Assert.True(validator.IsValidForGeneration(shortCode));
    }

    [Theory]
    [InlineData("")]
    [InlineData("ABC12")]
    [InlineData("ABC1234")]
    [InlineData("ABC-12")]
    [InlineData("ABC 12")]
    [InlineData("ABC_12")]
    public void IsValidForGeneration_ReturnsFalse_ForInvalidCodes(string shortCode)
    {
        Assert.False(validator.IsValidForGeneration(shortCode));
    }

    [Theory]
    [InlineData("a")]
    [InlineData("Ab12Cd")]
    [InlineData("LongerLegacyCode12")]
    [InlineData("A1B2C3D4E5F6G7H8I9J0K1L2M3N4O5P6")]
    public void IsValidForLookup_AcceptsLegacyLengthsInAsciiAlphanumericRange(string shortCode)
    {
        Assert.True(validator.IsValidForLookup(shortCode));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("A1B2C3D4E5F6G7H8I9J0K1L2M3N4O5P6Q7")]
    [InlineData("ABC-12")]
    [InlineData("ABC 12")]
    [InlineData("naïve1")]
    public void IsValidForLookup_RejectsBlankOversizeOrNonAlphanumericCodes(string shortCode)
    {
        Assert.False(validator.IsValidForLookup(shortCode));
    }
}
