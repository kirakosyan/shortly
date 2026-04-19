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
        Assert.Contains("Search Links", html);
        Assert.Contains("Basic Dashboard", html);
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
        if (createResponse.StatusCode != HttpStatusCode.Created)
        {
            var body = await createResponse.Content.ReadAsStringAsync();
            throw new Xunit.Sdk.XunitException(
                $"Expected 201 Created but received {(int)createResponse.StatusCode}: {body}");
        }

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

    [Fact]
    public async Task LinkDetails_ExposeStoredVisitTelemetry()
    {
        using var createResponse = await fixture.Client.PostAsJsonAsync(
            "/api/short-urls",
            new CreateShortUrlRequest(
                $"https://example.com/details-{Guid.NewGuid():N}",
                fixture.PrimaryDomain));

        createResponse.EnsureSuccessStatusCode();
        var created = await createResponse.Content.ReadFromJsonAsync<ShortUrlResponse>();
        Assert.NotNull(created);

        using var visitRequest = new HttpRequestMessage(HttpMethod.Get, $"/c/{created.ShortCode}");
        visitRequest.Headers.TryAddWithoutValidation("X-Forwarded-For", "203.0.113.24");
        visitRequest.Headers.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9");
        visitRequest.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/123.0.0.0 Safari/537.36");
        visitRequest.Headers.Referrer = new Uri("https://referrer.example/reports");

        using var visitResponse = await fixture.Client.SendAsync(visitRequest);
        Assert.Equal(HttpStatusCode.Redirect, visitResponse.StatusCode);

        var details = await fixture.Client.GetFromJsonAsync<ShortUrlDetailsResponse>($"/api/short-urls/{created.Id}/details");
        Assert.NotNull(details);
        Assert.Equal(created.ShortCode, details.ShortCode);
        Assert.Equal(1, details.TotalClicks);
        Assert.Equal(1, details.UniqueVisitors);
        Assert.Single(details.Visits);

        var visit = details.Visits[0];
        Assert.Equal("203.0.113.24", visit.RemoteIp);
        Assert.Equal("Desktop", visit.DeviceType);
        Assert.Equal("Google Chrome", visit.BrowserName);
        Assert.Equal("123.0.0.0", visit.BrowserVersion);
        Assert.Equal("Windows", visit.OperatingSystem);
        Assert.Equal("en-US,en;q=0.9", visit.AcceptLanguage?.Replace(" ", string.Empty, StringComparison.Ordinal));
        Assert.Equal("https://referrer.example/reports", visit.Referrer);
        Assert.Equal("referrer.example", visit.ReferrerHost);
        Assert.Contains("Chrome/123.0.0.0", visit.UserAgent, StringComparison.Ordinal);
        Assert.False(visit.IsBot);
    }

    [Fact]
    public async Task AuthenticatedIdentity_AndAnalyticsEndpoints_Work()
    {
        var currentUser = await fixture.Client.GetFromJsonAsync<AuthUserResponse>("/api/auth/me");
        Assert.NotNull(currentUser);
        Assert.Equal(fixture.TestUserDisplayName, currentUser.DisplayName);
        Assert.Equal(fixture.TestUserEmail, currentUser.Email);
        Assert.True(currentUser.IsBypassMode);

        using var firstCreateResponse = await fixture.Client.PostAsJsonAsync(
            "/api/short-urls",
            new CreateShortUrlRequest("https://example.com/phase-2-analytics", fixture.PrimaryDomain));

        if (!firstCreateResponse.IsSuccessStatusCode)
        {
            throw new Xunit.Sdk.XunitException(await firstCreateResponse.Content.ReadAsStringAsync());
        }

        using var secondCreateResponse = await fixture.Client.PostAsJsonAsync(
            "/api/short-urls",
            new CreateShortUrlRequest("https://example.com/phase-2-dashboard", fixture.SecondaryDomain));

        if (!secondCreateResponse.IsSuccessStatusCode)
        {
            throw new Xunit.Sdk.XunitException(await secondCreateResponse.Content.ReadAsStringAsync());
        }

        for (var index = 0; index < 11; index++)
        {
            using var extraCreateResponse = await fixture.Client.PostAsJsonAsync(
                "/api/short-urls",
                new CreateShortUrlRequest($"https://example.com/phase-2-pageable-{index}", fixture.PrimaryDomain));

            if (!extraCreateResponse.IsSuccessStatusCode)
            {
                throw new Xunit.Sdk.XunitException(await extraCreateResponse.Content.ReadAsStringAsync());
            }
        }

        var search = await fixture.Client.GetFromJsonAsync<ShortUrlSearchResponse>("/api/search/short-urls?query=phase-2&page=1&take=10");
        Assert.NotNull(search);
        Assert.True(search.TotalCount >= 13);
        Assert.Equal(1, search.PageNumber);
        Assert.Equal(10, search.PageSize);
        Assert.True(search.TotalPages >= 2);
        Assert.Equal(10, search.Items.Count);
        Assert.Contains(search.Items, item => item.Url.Contains("phase-2", StringComparison.Ordinal));
        Assert.All(search.Items, item => Assert.Equal(fixture.TestUserDisplayName, item.CreatedByDisplayName));

        var nextPage = await fixture.Client.GetFromJsonAsync<ShortUrlSearchResponse>("/api/search/short-urls?query=phase-2&page=2&take=10");
        Assert.NotNull(nextPage);
        Assert.Equal(2, nextPage.PageNumber);
        Assert.NotEmpty(nextPage.Items);
        Assert.True(nextPage.Items.Count < 10);
        Assert.Contains(nextPage.Items, item => item.Url.Contains("phase-2-pageable", StringComparison.Ordinal));

        using var dashboardResponse = await fixture.Client.GetAsync("/api/dashboard");
        if (!dashboardResponse.IsSuccessStatusCode)
        {
            throw new Xunit.Sdk.XunitException(await dashboardResponse.Content.ReadAsStringAsync());
        }

        var dashboard = await dashboardResponse.Content.ReadFromJsonAsync<DashboardResponse>();
        Assert.NotNull(dashboard);
        Assert.True(dashboard.TotalLinksCreated >= 2);
        Assert.Contains(dashboard.TopDomains, item => item.Label == fixture.PrimaryDomain);
        Assert.Contains(dashboard.TopCreators, item => item.Label.Contains(fixture.TestUserDisplayName, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ShortCodeLookup_IsCaseSensitive()
    {
        var createRequest = new CreateShortUrlRequest(
            $"https://example.com/case-sensitive-{Guid.NewGuid():N}",
            fixture.PrimaryDomain);

        using var createResponse = await fixture.Client.PostAsJsonAsync("/api/short-urls", createRequest);
        createResponse.EnsureSuccessStatusCode();

        var created = await createResponse.Content.ReadFromJsonAsync<ShortUrlResponse>();
        Assert.NotNull(created);

        var letterIndex = created.ShortCode.ToCharArray().AsSpan().IndexOfAnyInRange('A', 'z');
        Assert.True(
            letterIndex >= 0 && char.IsLetter(created.ShortCode[letterIndex]),
            $"Expected generated short code to contain at least one letter, got '{created.ShortCode}'.");

        var flippedCharacters = created.ShortCode.ToCharArray();
        var originalCharacter = flippedCharacters[letterIndex];
        flippedCharacters[letterIndex] = char.IsUpper(originalCharacter)
            ? char.ToLowerInvariant(originalCharacter)
            : char.ToUpperInvariant(originalCharacter);
        var mismatchedShortCode = new string(flippedCharacters);

        using var exactResponse = await fixture.Client.GetAsync($"/c/{created.ShortCode}");
        Assert.Equal(HttpStatusCode.Redirect, exactResponse.StatusCode);

        using var mismatchedResponse = await fixture.Client.GetAsync($"/c/{mismatchedShortCode}");
        Assert.Equal(HttpStatusCode.NotFound, mismatchedResponse.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoints_RejectAnonymousRequests_WhenBypassDisabled()
    {
        using var anonymousClient = fixture.CreateClient(bypassAuthentication: false, allowAutoRedirect: false);

        using var rootResponse = await anonymousClient.GetAsync("/");
        Assert.Equal(HttpStatusCode.Redirect, rootResponse.StatusCode);
        Assert.Contains("/sign-in", rootResponse.Headers.Location?.OriginalString, StringComparison.Ordinal);

        using var apiResponse = await anonymousClient.GetAsync("/api/dashboard");
        Assert.Equal(HttpStatusCode.Unauthorized, apiResponse.StatusCode);
    }
}
