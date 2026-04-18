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

    private ShortlyApiFactory factory = null!;

    public HttpClient Client { get; private set; } = null!;

    public string PrimaryDomain => primaryDomain;

    public string SecondaryDomain => secondaryDomain;

    public string ConnectionString =>
        $"Server=(localdb)\\MSSQLLocalDB;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True";

    public async Task InitializeAsync()
    {
        await EnsureLocalDbStartedAsync();

        factory = new ShortlyApiFactory(ConnectionString, primaryDomain, secondaryDomain);
        Client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        using var response = await Client.GetAsync("/");
        response.EnsureSuccessStatusCode();
    }

    public async Task DisposeAsync()
    {
        Client?.Dispose();

        if (factory is not null)
        {
            await factory.DisposeAsync();
        }

        var options = new DbContextOptionsBuilder<ShortlyDbContext>()
            .UseSqlServer(ConnectionString)
            .Options;

        await using var dbContext = new ShortlyDbContext(options);
        await dbContext.Database.EnsureDeletedAsync();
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
        string secondaryDomain) : WebApplicationFactory<Program>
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
                    ["PredefinedDomains:Items:1"] = secondaryDomain
                });
            });
        }
    }
}
