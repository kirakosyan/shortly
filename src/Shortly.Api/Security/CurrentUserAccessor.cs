using System.Security.Claims;

namespace Shortly.Api.Security;

public sealed class CurrentUserAccessor(IHttpContextAccessor httpContextAccessor)
{
    public CurrentUser GetRequired()
    {
        var principal = httpContextAccessor.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true)
        {
            throw new InvalidOperationException("An authenticated user is required for this operation.");
        }

        var objectId =
            principal.FindFirstValue("oid") ??
            principal.FindFirstValue(ClaimTypes.NameIdentifier) ??
            throw new InvalidOperationException("The authenticated user does not expose an object identifier claim.");

        var email =
            principal.FindFirstValue("preferred_username") ??
            principal.FindFirstValue(ClaimTypes.Email) ??
            string.Empty;

        var displayName =
            principal.FindFirstValue("name") ??
            principal.FindFirstValue(ClaimTypes.Name) ??
            email;

        return new CurrentUser(objectId, displayName, email);
    }
}

public sealed record CurrentUser(string ObjectId, string DisplayName, string Email);
