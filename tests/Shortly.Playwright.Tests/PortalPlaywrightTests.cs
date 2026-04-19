using System.Text.RegularExpressions;
using System.Net;
using System.Net.Http.Json;
using Microsoft.Playwright;
using Shortly.Api.Contracts;
using static Microsoft.Playwright.Assertions;

namespace Shortly.Playwright.Tests;

[Collection(PortalPlaywrightCollection.Name)]
public sealed class PortalPlaywrightTests(PortalPlaywrightFixture fixture)
{
    [Fact]
    public async Task Portal_SwitchesTabs_AndSupportsBrowserHistory()
    {
        var page = await fixture.NewPageAsync();

        await page.GotoAsync(fixture.BaseUrl);
        await AssertActiveViewAsync(page, "workbench", "#workbench");

        await page.GetByTestId("view-insights-tab").ClickAsync();
        await AssertActiveViewAsync(page, "insights", "#insights");

        await page.GetByTestId("view-workbench-tab").ClickAsync();
        await AssertActiveViewAsync(page, "workbench", "#workbench");

        await page.GoBackAsync();
        await AssertActiveViewAsync(page, "insights", "#insights");

        await page.GoBackAsync();
        await AssertActiveViewAsync(page, "workbench", "#workbench");

        await page.GoForwardAsync();
        await AssertActiveViewAsync(page, "insights", "#insights");

        await page.GoForwardAsync();
        await AssertActiveViewAsync(page, "workbench", "#workbench");

        await page.CloseAsync();
    }

    [Theory]
    [InlineData("#insights", "insights", "#insights")]
    [InlineData("#search", "insights", "#insights")]
    [InlineData("#dashboard", "insights", "#insights")]
    [InlineData("#workbench", "workbench", "#workbench")]
    [InlineData("#shortener", "workbench", "#workbench")]
    [InlineData("#domains", "workbench", "#workbench")]
    [InlineData("#qr", "workbench", "#workbench")]
    public async Task Portal_ResolvesCanonicalTabs_FromDirectAndLegacyHashes(
        string hash,
        string expectedView,
        string expectedCanonicalHash)
    {
        var page = await fixture.NewPageAsync();

        await page.GotoAsync(fixture.BaseUrl + hash);
        await AssertActiveViewAsync(page, expectedView, expectedCanonicalHash);

        await page.CloseAsync();
    }

    [Fact]
    public async Task Portal_CreatesShortUrls_AndGeneratesQrCodes()
    {
        var page = await fixture.NewPageAsync();

        await page.GotoAsync(fixture.BaseUrl);

        await Expect(page).ToHaveTitleAsync(new Regex("Shortly Portal"));
        await Expect(page.GetByTestId("current-user-name")).ToHaveTextAsync(fixture.TestUserDisplayName);
        await page.GetByTestId("shorten-url").FillAsync("https://example.com/articles/phase-15");
        await page.GetByTestId("shorten-submit").ClickAsync();

        await Expect(page.GetByTestId("created-card")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("created-state")).ToHaveTextAsync("Created");
        await Expect(page.GetByTestId("created-domain")).ToHaveTextAsync(fixture.PrimaryDomain);

        await page.GetByTestId("use-short-url-for-qr").ClickAsync();
        await page.GetByTestId("generate-qr-submit").ClickAsync();

        await Expect(page.GetByTestId("qr-preview")).ToBeVisibleAsync();

        await page.CloseAsync();
    }

    [Fact]
    public async Task Portal_SearchesLinks_AndRefreshesDashboardMetrics()
    {
        var queryToken = $"phase-2-dashboard-{Guid.NewGuid():N}";

        using var apiClient = new HttpClient
        {
            BaseAddress = new Uri(fixture.BaseUrl)
        };

        ShortUrlResponse? firstCreated = null;
        for (var index = 0; index < 12; index++)
        {
            using var createResponse = await apiClient.PostAsJsonAsync(
                "/api/short-urls",
                new CreateShortUrlRequest(
                    $"https://example.com/reports/{queryToken}-{index}",
                    fixture.PrimaryDomain));

            createResponse.EnsureSuccessStatusCode();

            var created = await createResponse.Content.ReadFromJsonAsync<ShortUrlResponse>();
            if (index == 0)
            {
                firstCreated = created;
            }
        }

        var page = await fixture.NewPageAsync();

        await page.GotoAsync(fixture.BaseUrl);
        await page.GetByTestId("view-insights-tab").ClickAsync();
        await Expect(page.GetByTestId("insights-view")).ToBeVisibleAsync();
        Assert.NotNull(firstCreated);

        using var httpClient = new HttpClient(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false
        });

        using var visitResponse = await httpClient.GetAsync(firstCreated.ShortUrl);
        Assert.Equal(HttpStatusCode.Redirect, visitResponse.StatusCode);

        await page.GetByTestId("search-query").FillAsync(queryToken);
        await page.GetByTestId("search-submit").ClickAsync();

        await Expect(page.GetByTestId("search-page-indicator")).ToHaveTextAsync("Page 1 of 2");
        await Expect(page.GetByTestId("search-count")).ToHaveTextAsync("1-10 of 12");
        await Expect(page.GetByTestId("search-row")).ToHaveCountAsync(10);
        await Expect(page.GetByTestId("search-results")).ToContainTextAsync(queryToken);
        await Expect(page.GetByTestId("search-results")).ToContainTextAsync(fixture.TestUserDisplayName);

        await page.GetByTestId("search-next-page").ClickAsync();

        await Expect(page.GetByTestId("search-page-indicator")).ToHaveTextAsync("Page 2 of 2");
        await Expect(page.GetByTestId("search-count")).ToHaveTextAsync("11-12 of 12");
        await Expect(page.GetByTestId("search-row")).ToHaveCountAsync(2);
        await Expect(page.GetByTestId("search-results")).ToContainTextAsync($"{queryToken}-0");

        await page.GetByTestId("dashboard-refresh").ClickAsync();

        await Expect(page.GetByTestId("dashboard-total-links")).Not.ToHaveTextAsync("0");
        await Expect(page.GetByTestId("dashboard-total-clicks")).Not.ToHaveTextAsync("0");
        await Expect(page.GetByTestId("dashboard-top-creators")).ToContainTextAsync(fixture.TestUserDisplayName);

        await page.CloseAsync();
    }

    [Fact]
    public async Task Portal_ManagesDomains_FromTheBrowser()
    {
        var page = await fixture.NewPageAsync();

        await page.GotoAsync(fixture.BaseUrl);

        await page.GetByTestId("new-domain").FillAsync("portal-ui.test");
        await page.GetByTestId("add-domain-submit").ClickAsync();

        var lastDomainRow = page.GetByTestId("domain-row").Last;
        await Expect(lastDomainRow.GetByTestId("domain-inline-input")).ToHaveValueAsync("portal-ui.test");
        await Expect(page.Locator("#shorten-domain")).ToContainTextAsync("portal-ui.test");

        await lastDomainRow.GetByTestId("domain-inline-input").FillAsync("portal-edited-ui.test");
        await lastDomainRow.GetByTestId("domain-save").ClickAsync();

        await Expect(page.GetByTestId("domain-feedback")).ToContainTextAsync("Domain updated.");
        await Expect(page.Locator("#shorten-domain")).ToContainTextAsync("portal-edited-ui.test");

        page.Dialog += async (_, dialog) => await dialog.AcceptAsync();
        await lastDomainRow.GetByTestId("domain-delete").ClickAsync();

        await Expect(page.GetByTestId("domain-feedback")).ToContainTextAsync("Domain removed from the active list.");
        await Expect(page.Locator("#shorten-domain")).Not.ToContainTextAsync("portal-edited-ui.test");

        await page.CloseAsync();
    }

    [Fact]
    public async Task ShortCodeLookup_IsCaseSensitive_EndToEnd()
    {
        using var apiClient = new HttpClient
        {
            BaseAddress = new Uri(fixture.BaseUrl)
        };

        using var createResponse = await apiClient.PostAsJsonAsync(
            "/api/short-urls",
            new CreateShortUrlRequest(
                $"https://example.com/case-sensitive-{Guid.NewGuid():N}",
                fixture.PrimaryDomain));

        createResponse.EnsureSuccessStatusCode();
        var created = await createResponse.Content.ReadFromJsonAsync<ShortUrlResponse>();
        Assert.NotNull(created);

        var flippedCharacters = created.ShortCode.ToCharArray();
        var letterIndex = Array.FindIndex(flippedCharacters, char.IsLetter);
        Assert.True(
            letterIndex >= 0,
            $"Expected generated short code to contain at least one letter, got '{created.ShortCode}'.");

        var originalCharacter = flippedCharacters[letterIndex];
        flippedCharacters[letterIndex] = char.IsUpper(originalCharacter)
            ? char.ToLowerInvariant(originalCharacter)
            : char.ToUpperInvariant(originalCharacter);
        var mismatchedShortCode = new string(flippedCharacters);

        using var redirectClient = new HttpClient(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false
        })
        {
            BaseAddress = new Uri(fixture.BaseUrl)
        };

        using var exactResponse = await redirectClient.GetAsync($"/c/{created.ShortCode}");
        Assert.Equal(HttpStatusCode.Redirect, exactResponse.StatusCode);

        using var mismatchedResponse = await redirectClient.GetAsync($"/c/{mismatchedShortCode}");
        Assert.Equal(HttpStatusCode.NotFound, mismatchedResponse.StatusCode);
    }

    [Fact]
    public async Task Portal_ShowsValidation_AndReuseStates()
    {
        var page = await fixture.NewPageAsync();

        await page.GotoAsync(fixture.BaseUrl);

        await page.GetByTestId("new-domain").FillAsync("https://bad-domain.test");
        await page.GetByTestId("add-domain-submit").ClickAsync();
        await Expect(page.GetByTestId("domain-feedback")).ToContainTextAsync("without a scheme");

        await page.GetByTestId("shorten-url").FillAsync("https://example.com/reuse-me");
        await page.GetByTestId("shorten-submit").ClickAsync();
        await Expect(page.GetByTestId("created-state")).ToHaveTextAsync("Created");

        var firstShortCode = await page.GetByTestId("created-short-code").TextContentAsync();

        await page.GetByTestId("shorten-submit").ClickAsync();
        await Expect(page.GetByTestId("created-state")).ToHaveTextAsync("Reused");
        await Expect(page.GetByTestId("shorten-feedback")).ToContainTextAsync("reused");

        var reusedShortCode = await page.GetByTestId("created-short-code").TextContentAsync();
        if (!string.Equals(firstShortCode, reusedShortCode, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The reused short code did not match the original short code.");
        }

        await page.CloseAsync();
    }

    private static async Task AssertActiveViewAsync(IPage page, string activeView, string expectedHash)
    {
        var workbenchTab = page.GetByTestId("view-workbench-tab");
        var insightsTab = page.GetByTestId("view-insights-tab");
        var workbenchView = page.GetByTestId("workbench-view");
        var insightsView = page.GetByTestId("insights-view");
        var shortenerPanel = page.GetByTestId("shorten-form");
        var searchPanel = page.GetByTestId("search-form");

        await Expect(page).ToHaveURLAsync(new Regex($"{Regex.Escape(expectedHash)}$"));

        if (string.Equals(activeView, "insights", StringComparison.Ordinal))
        {
            await Expect(insightsView).ToBeVisibleAsync();
            await Expect(workbenchView).ToBeHiddenAsync();
            await Expect(searchPanel).ToBeVisibleAsync();
            await Expect(shortenerPanel).ToBeHiddenAsync();
            await Expect(insightsTab).ToHaveAttributeAsync("aria-selected", "true");
            await Expect(workbenchTab).ToHaveAttributeAsync("aria-selected", "false");
            return;
        }

        await Expect(workbenchView).ToBeVisibleAsync();
        await Expect(insightsView).ToBeHiddenAsync();
        await Expect(shortenerPanel).ToBeVisibleAsync();
        await Expect(searchPanel).ToBeHiddenAsync();
        await Expect(workbenchTab).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(insightsTab).ToHaveAttributeAsync("aria-selected", "false");
    }
}
