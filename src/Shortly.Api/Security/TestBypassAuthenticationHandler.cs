using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Shortly.Api.Options;

namespace Shortly.Api.Security;

public sealed class TestBypassAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> schemeOptions,
    IOptionsMonitor<PortalAuthenticationOptions> portalAuthenticationOptions,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(schemeOptions, logger, encoder)
{
    public const string SchemeName = "TestBypass";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var options = portalAuthenticationOptions.CurrentValue;
        if (!options.BypassAuthentication)
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var headerName = options.TestUserHeaderName.Trim();
        var requestedIdentity = string.IsNullOrWhiteSpace(headerName)
            ? null
            : Request.Headers[headerName].FirstOrDefault();

        var email = string.IsNullOrWhiteSpace(requestedIdentity)
            ? options.TestUserEmail
            : requestedIdentity.Trim();

        var displayName = string.IsNullOrWhiteSpace(requestedIdentity)
            ? options.TestUserDisplayName
            : requestedIdentity.Trim();

        var objectId = string.Equals(email, options.TestUserEmail, StringComparison.OrdinalIgnoreCase)
            ? options.TestUserObjectId
            : CreateDeterministicObjectId(email);

        var claims = new List<Claim>
        {
            new("oid", objectId),
            new(ClaimTypes.NameIdentifier, objectId),
            new("name", displayName),
            new(ClaimTypes.Name, displayName),
            new("preferred_username", email),
            new(ClaimTypes.Email, email)
        };

        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }

    private static string CreateDeterministicObjectId(string input)
    {
        Span<byte> bytes = stackalloc byte[16];
        SHA256.HashData(Encoding.UTF8.GetBytes(input)).AsSpan(0, 16).CopyTo(bytes);
        return new Guid(bytes).ToString();
    }
}
