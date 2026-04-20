using Shortly.Api.Services;

namespace Shortly.Api.Tests;

public sealed class ShortCodeGeneratorTests
{
    [Fact]
    public void Generate_UsesRequestedLengthAndAllowedCharacters()
    {
        var generator = new ShortCodeGenerator();

        for (var index = 0; index < 256; index++)
        {
            var shortCode = generator.Generate(6);

            Assert.Equal(6, shortCode.Length);
            Assert.All(shortCode, character => Assert.True(char.IsAsciiLetterOrDigit(character)));
        }
    }
}
