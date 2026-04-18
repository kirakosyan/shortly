namespace Shortly.Playwright.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PortalPlaywrightCollection : ICollectionFixture<PortalPlaywrightFixture>
{
    public const string Name = "PortalPlaywright";
}
