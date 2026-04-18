using System.Net;
using System.Net.Http.Json;
using Shortly.Api.Contracts;

namespace Shortly.Api.Tests;

[Collection(SmokeTestCollection.Name)]
public sealed class ShortUrlSmokeTests(SmokeTestFixture fixture)
{
    [Fact]
    public async Task PortalRoot_ReturnsHtmlShell()
    {
        using var response = await fixture.Client.GetAsync("/");
        response.EnsureSuccessStatusCode();

        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Short URL Builder", html);
        Assert.Contains("Predefined Domains", html);
        Assert.Contains("QR Generator", html);
    }

    [Fact]
    public async Task Startup_AppliesMigrationsAndSeedsConfiguredDomains()
    {
        var domains = await fixture.Client.GetFromJsonAsync<IReadOnlyList<DomainResponse>>("/api/domains");

        Assert.NotNull(domains);
        Assert.Equal(2, domains.Count);
        Assert.Equal(fixture.PrimaryDomain, domains[0].Domain);
        Assert.True(domains[0].IsDefault);
    }

    [Fact]
    public async Task CreateShortUrl_AndRedirectFlow_Works()
    {
        var createRequest = new CreateShortUrlRequest(
            "https://example.com/some/very/long/path",
            fixture.PrimaryDomain);

        using var createResponse = await fixture.Client.PostAsJsonAsync("/api/short-urls", createRequest);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var created = await createResponse.Content.ReadFromJsonAsync<ShortUrlResponse>();
        Assert.NotNull(created);
        Assert.Equal(fixture.PrimaryDomain, created.Domain);
        Assert.False(created.WasReused);
        Assert.Matches("^[A-Za-z0-9]{6}$", created.ShortCode);
        Assert.Equal($"https://{fixture.PrimaryDomain}/c/{created.ShortCode}", created.ShortUrl);

        using var reusedResponse = await fixture.Client.PostAsJsonAsync("/api/short-urls", createRequest);
        Assert.Equal(HttpStatusCode.OK, reusedResponse.StatusCode);

        var reused = await reusedResponse.Content.ReadFromJsonAsync<ShortUrlResponse>();
        Assert.NotNull(reused);
        Assert.True(reused.WasReused);
        Assert.Equal(created.ShortCode, reused.ShortCode);

        using var redirectResponse = await fixture.Client.GetAsync($"/c/{created.ShortCode}");
        Assert.Equal(HttpStatusCode.Redirect, redirectResponse.StatusCode);
        Assert.Equal(
            new Uri("https://example.com/some/very/long/path"),
            redirectResponse.Headers.Location);
    }
}
