using System.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Shortly.Api;
using Shortly.Api.Data;

namespace Shortly.Api.Tests;

public sealed class SmokeTestFixture : IAsyncLifetime
{
    private readonly string databaseName = $"Shortly.Tests.{Guid.NewGuid():N}";
    private readonly string primaryDomain = "test.short";
    private readonly string secondaryDomain = "backup.test.short";
    private readonly List<ShortlyApiFactory> ownedFactories = [];

    private ShortlyApiFactory factory = null!;

    public HttpClient Client { get; private set; } = null!;

    public string PrimaryDomain => primaryDomain;

    public string SecondaryDomain => secondaryDomain;

    public string TestUserDisplayName => "Portal Test User";

    public string TestUserEmail => "portal.test.user@local.test";

    public string ConnectionString =>
        $"Server=(localdb)\\MSSQLLocalDB;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True";

    public async Task InitializeAsync()
    {
        await EnsureLocalDbStartedAsync();

        factory = new ShortlyApiFactory(
            ConnectionString,
            primaryDomain,
            secondaryDomain,
            bypassAuthentication: true,
            TestUserDisplayName,
            TestUserEmail);

        Client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        using var response = await Client.GetAsync("/");
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new HttpRequestException(
                $"The Shortly API failed its startup probe with status {(int)response.StatusCode}: {body}",
                null,
                response.StatusCode);
        }
    }

    public async Task DisposeAsync()
    {
        Client?.Dispose();

        if (factory is not null)
        {
            await factory.DisposeAsync();
        }

        foreach (var ownedFactory in ownedFactories)
        {
            await ownedFactory.DisposeAsync();
        }

        var options = new DbContextOptionsBuilder<ShortlyDbContext>()
            .UseSqlServer(ConnectionString)
            .Options;

        await using var dbContext = new ShortlyDbContext(options);
        await dbContext.Database.EnsureDeletedAsync();
    }

    public HttpClient CreateClient(bool bypassAuthentication, bool allowAutoRedirect = false)
    {
        var ownedFactory = new ShortlyApiFactory(
            ConnectionString,
            primaryDomain,
            secondaryDomain,
            bypassAuthentication,
            TestUserDisplayName,
            TestUserEmail);

        ownedFactories.Add(ownedFactory);

        return ownedFactory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = allowAutoRedirect
        });
    }

    private static async Task EnsureLocalDbStartedAsync()
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "sqllocaldb",
            Arguments = "start MSSQLLocalDB",
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Unable to start the sqllocaldb process.");

        var standardOutput = await process.StandardOutput.ReadToEndAsync();
        var standardError = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        if (process.ExitCode != 0 &&
            !standardOutput.Contains("already running", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"sqllocaldb start MSSQLLocalDB failed with exit code {process.ExitCode}: {standardError}");
        }
    }

    private sealed class ShortlyApiFactory(
        string connectionString,
        string primaryDomain,
        string secondaryDomain,
        bool bypassAuthentication,
        string testUserDisplayName,
        string testUserEmail) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configurationBuilder) =>
            {
                configurationBuilder.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:ShortlyDatabase"] = connectionString,
                    ["ShortLink:Scheme"] = "https",
                    ["PredefinedDomains:Items:0"] = primaryDomain,
                    ["PredefinedDomains:Items:1"] = secondaryDomain,
                    ["Authentication:BypassAuthentication"] = bypassAuthentication.ToString(),
                    ["Authentication:TestUserObjectId"] = "00000000-0000-0000-0000-000000000001",
                    ["Authentication:TestUserDisplayName"] = testUserDisplayName,
                    ["Authentication:TestUserEmail"] = testUserEmail,
                    ["Authentication:AzureAd:TenantId"] = "test-tenant",
                    ["Authentication:AzureAd:ClientId"] = "test-client-id"
                });
            });
        }
    }
}
