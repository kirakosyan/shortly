using System.Diagnostics;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Shortly.Api.Data;

namespace Shortly.Playwright.Tests;

public sealed class PortalPlaywrightFixture : IAsyncLifetime
{
    private readonly StringBuilder standardOutput = new();
    private readonly StringBuilder standardError = new();
    private readonly string databaseName = $"Shortly.Playwright.{Guid.NewGuid():N}";
    private readonly int port = GetFreePort();

    private Process? apiProcess;

    public IPlaywright Playwright { get; private set; } = null!;

    public IBrowser Browser { get; private set; } = null!;

    public string BaseUrl => $"http://127.0.0.1:{port}";

    public string PrimaryDomain => $"127.0.0.1:{port}";

    public string TestUserDisplayName => "Portal Test User";

    public string TestUserEmail => "portal.test.user@local.test";

    public string ConnectionString =>
        $"Server=(localdb)\\MSSQLLocalDB;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True";

    public async Task InitializeAsync()
    {
        await EnsureLocalDbStartedAsync();

        Playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        Browser = await Playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = true
        });

        StartApiProcess();
        await WaitForApiReadyAsync();
    }

    public async Task DisposeAsync()
    {
        if (Browser is not null)
        {
            await Browser.DisposeAsync();
        }

        Playwright?.Dispose();

        if (apiProcess is not null && !apiProcess.HasExited)
        {
            apiProcess.Kill(entireProcessTree: true);
            await apiProcess.WaitForExitAsync();
        }

        try
        {
            var options = new DbContextOptionsBuilder<ShortlyDbContext>()
                .UseSqlServer(ConnectionString)
                .Options;

            await using var dbContext = new ShortlyDbContext(options);
            await dbContext.Database.EnsureDeletedAsync();
        }
        catch
        {
            // Cleanup should not hide the test result.
        }
    }

    public async Task<IPage> NewPageAsync()
    {
        var context = await Browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = BaseUrl
        });

        return await context.NewPageAsync();
    }

    private void StartApiProcess()
    {
        var repositoryRoot = FindRepositoryRoot();
        var contentRoot = Path.Combine(repositoryRoot, "src", "Shortly.Api");
        var apiAssemblyPath = ResolveApiAssemblyPath(repositoryRoot);
        var startInfo = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = $"exec \"{apiAssemblyPath}\" --urls {BaseUrl} --contentRoot \"{contentRoot}\"",
            WorkingDirectory = repositoryRoot,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Testing";
        startInfo.Environment["ConnectionStrings__ShortlyDatabase"] = ConnectionString;
        startInfo.Environment["ShortLink__Scheme"] = "http";
        startInfo.Environment["PredefinedDomains__Items__0"] = PrimaryDomain;
        startInfo.Environment["PredefinedDomains__Items__1"] = "sho.rt";
        startInfo.Environment["Authentication__BypassAuthentication"] = "true";
        startInfo.Environment["Authentication__TestUserObjectId"] = "00000000-0000-0000-0000-000000000001";
        startInfo.Environment["Authentication__TestUserDisplayName"] = TestUserDisplayName;
        startInfo.Environment["Authentication__TestUserEmail"] = TestUserEmail;
        startInfo.Environment["Authentication__AzureAd__TenantId"] = "test-tenant";
        startInfo.Environment["Authentication__AzureAd__ClientId"] = "test-client-id";
        startInfo.Environment["Logging__LogLevel__Default"] = "Warning";

        apiProcess = new Process
        {
            StartInfo = startInfo,
            EnableRaisingEvents = true
        };

        apiProcess.OutputDataReceived += (_, eventArgs) =>
        {
            if (eventArgs.Data is not null)
            {
                standardOutput.AppendLine(eventArgs.Data);
            }
        };

        apiProcess.ErrorDataReceived += (_, eventArgs) =>
        {
            if (eventArgs.Data is not null)
            {
                standardError.AppendLine(eventArgs.Data);
            }
        };

        if (!apiProcess.Start())
        {
            throw new InvalidOperationException("The Shortly API process failed to start.");
        }

        apiProcess.BeginOutputReadLine();
        apiProcess.BeginErrorReadLine();
    }

    private async Task WaitForApiReadyAsync()
    {
        using var httpClient = new HttpClient
        {
            BaseAddress = new Uri(BaseUrl)
        };

        var timeoutAt = DateTimeOffset.UtcNow.AddSeconds(25);

        while (DateTimeOffset.UtcNow < timeoutAt)
        {
            if (apiProcess?.HasExited == true)
            {
                throw new InvalidOperationException(
                    $"The Shortly API exited before it became ready.{Environment.NewLine}" +
                    $"STDOUT:{Environment.NewLine}{standardOutput}{Environment.NewLine}" +
                    $"STDERR:{Environment.NewLine}{standardError}");
            }

            try
            {
                using var response = await httpClient.GetAsync("/api/health");
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch
            {
                // Startup race; retry until timeout.
            }

            await Task.Delay(350);
        }

        throw new TimeoutException(
            $"The Shortly API did not become ready in time.{Environment.NewLine}" +
            $"STDOUT:{Environment.NewLine}{standardOutput}{Environment.NewLine}" +
            $"STDERR:{Environment.NewLine}{standardError}");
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

    private static string FindRepositoryRoot()
    {
        var currentDirectory = new DirectoryInfo(AppContext.BaseDirectory);

        while (currentDirectory is not null)
        {
            if (File.Exists(Path.Combine(currentDirectory.FullName, "Shortly.slnx")))
            {
                return currentDirectory.FullName;
            }

            currentDirectory = currentDirectory.Parent;
        }

        throw new InvalidOperationException("Unable to locate the repository root from the test output directory.");
    }

    private static string ResolveApiAssemblyPath(string repositoryRoot)
    {
        var testOutputAssembly = Path.Combine(AppContext.BaseDirectory, "Shortly.Api.dll");
        if (File.Exists(testOutputAssembly))
        {
            return testOutputAssembly;
        }

        var sourceOutputAssembly = Path.Combine(
            repositoryRoot,
            "src",
            "Shortly.Api",
            "bin",
            "Debug",
            "net10.0",
            "Shortly.Api.dll");

        if (File.Exists(sourceOutputAssembly))
        {
            return sourceOutputAssembly;
        }

        throw new FileNotFoundException("Unable to locate Shortly.Api.dll for the Playwright host process.");
    }

    private static int GetFreePort()
    {
        using var listener = new TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        return ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
    }
}
