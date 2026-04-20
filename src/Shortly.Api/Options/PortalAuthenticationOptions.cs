using System.ComponentModel.DataAnnotations;

namespace Shortly.Api.Options;

public sealed class PortalAuthenticationOptions
{
    public const string SectionName = "Authentication";

    public bool BypassAuthentication { get; set; }

    [Required]
    public string TestUserObjectId { get; set; } = "00000000-0000-0000-0000-000000000001";

    [Required]
    public string TestUserDisplayName { get; set; } = "Shortly Test User";

    [Required]
    [EmailAddress]
    public string TestUserEmail { get; set; } = "shortly.test.user@local.test";

    [Required]
    public string TestUserHeaderName { get; set; } = "X-Test-User";

    public AzureAdAuthenticationOptions AzureAd { get; set; } = new();
}

public sealed class AzureAdAuthenticationOptions
{
    [Required]
    public string Instance { get; set; } = "https://login.microsoftonline.com/";

    public string TenantId { get; set; } = string.Empty;

    public string ClientId { get; set; } = string.Empty;

    public string? ClientSecret { get; set; }

    [Required]
    public string CallbackPath { get; set; } = "/signin-oidc";
}
