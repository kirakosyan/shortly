using System.Security.Cryptography;

namespace Shortly.Api.Services;

public sealed class ShortCodeGenerator
{
    private const string AllowedCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

    public string Generate(int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);

        var buffer = new char[length];

        for (var index = 0; index < buffer.Length; index++)
        {
            buffer[index] = AllowedCharacters[RandomNumberGenerator.GetInt32(AllowedCharacters.Length)];
        }

        return new string(buffer);
    }
}
