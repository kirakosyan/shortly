using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Shortly.Playwright.Tests;

[Collection(PortalPlaywrightCollection.Name)]
public sealed class PortalPlaywrightTests(PortalPlaywrightFixture fixture)
{
    [Fact]
    public async Task Portal_CreatesShortUrls_AndGeneratesQrCodes()
    {
        var page = await fixture.NewPageAsync();

        await page.GotoAsync(fixture.BaseUrl);

        await Expect(page).ToHaveTitleAsync(new Regex("Shortly Portal"));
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
}
