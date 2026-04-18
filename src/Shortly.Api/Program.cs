using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shortly.Api.Contracts;
using Shortly.Api.Data;
using Shortly.Api.Options;
using Shortly.Api.Services;

namespace Shortly.Api;

public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddProblemDetails();
        builder.Services.AddDbContext<ShortlyDbContext>(options =>
            options
                .UseSqlServer(builder.Configuration.GetConnectionString("ShortlyDatabase"))
                .ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning)));

        builder.Services
            .AddOptions<ShortCodeOptions>()
            .Bind(builder.Configuration.GetSection(ShortCodeOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        builder.Services
            .AddOptions<ShortLinkOptions>()
            .Bind(builder.Configuration.GetSection(ShortLinkOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        builder.Services
            .AddOptions<PredefinedDomainsOptions>()
            .Bind(builder.Configuration.GetSection(PredefinedDomainsOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(options => options.Items.Count > 0, "At least one predefined domain must be configured.")
            .ValidateOnStart();

        builder.Services.AddSingleton<ShortCodeGenerator>();
        builder.Services.AddSingleton<ShortCodeValidator>();
        builder.Services.AddSingleton<QrCodeService>();
        builder.Services.AddScoped<DomainSeeder>();
        builder.Services.AddScoped<DomainService>();
        builder.Services.AddScoped<ShortUrlService>();

        var app = builder.Build();

        await ApplyDatabaseMigrationsAndSeedAsync(app);
        app.UseExceptionHandler();
        app.UseDefaultFiles();
        app.UseStaticFiles();

        var api = app.MapGroup("/api");

        api.MapGet("/health", () => TypedResults.Ok(new
        {
            Service = "Shortly.Api",
            Status = "ok",
            Phase = "Phase1.5"
        }));

        api.MapGet("/domains", async (DomainService domainService, CancellationToken cancellationToken) =>
        {
            var domains = await domainService.GetActiveAsync(cancellationToken);
            return TypedResults.Ok(domains);
        });

        api.MapPost("/domains", async Task<IResult> (
            CreateDomainRequest request,
            DomainService domainService,
            CancellationToken cancellationToken) =>
        {
            var result = await domainService.CreateAsync(request, cancellationToken);

            return result.Status switch
            {
                DomainMutationStatus.Succeeded => TypedResults.Created(
                    $"/api/domains/{result.Entity!.Id}",
                    domainService.ToResponse(result.Entity, isDefault: false)),
                DomainMutationStatus.ValidationError => TypedResults.ValidationProblem(
                    CreateValidationProblem(result.ErrorField!, result.ErrorMessage!)),
                DomainMutationStatus.Conflict => TypedResults.Conflict(
                    new ProblemDetails
                    {
                        Title = "Domain conflict",
                        Detail = result.ErrorMessage,
                        Status = StatusCodes.Status409Conflict
                    }),
                _ => TypedResults.Problem("An unexpected domain creation outcome was returned.")
            };
        });

        api.MapPut("/domains/{id:guid}", async Task<IResult> (
            Guid id,
            UpdateDomainRequest request,
            DomainService domainService,
            CancellationToken cancellationToken) =>
        {
            var result = await domainService.UpdateAsync(id, request, cancellationToken);

            return result.Status switch
            {
                DomainMutationStatus.Succeeded => TypedResults.Ok(
                    domainService.ToResponse(result.Entity!, isDefault: false)),
                DomainMutationStatus.ValidationError => TypedResults.ValidationProblem(
                    CreateValidationProblem(result.ErrorField!, result.ErrorMessage!)),
                DomainMutationStatus.Conflict => TypedResults.Conflict(
                    new ProblemDetails
                    {
                        Title = "Domain conflict",
                        Detail = result.ErrorMessage,
                        Status = StatusCodes.Status409Conflict
                    }),
                DomainMutationStatus.NotFound => TypedResults.NotFound(),
                _ => TypedResults.Problem("An unexpected domain update outcome was returned.")
            };
        });

        api.MapDelete("/domains/{id:guid}", async Task<IResult> (
            Guid id,
            DomainService domainService,
            CancellationToken cancellationToken) =>
        {
            var result = await domainService.DeleteAsync(id, cancellationToken);
            return result.WasDeleted ? TypedResults.NoContent() : TypedResults.NotFound();
        });

        api.MapPost("/short-urls", async Task<IResult> (
            CreateShortUrlRequest request,
            ShortUrlService shortUrlService,
            CancellationToken cancellationToken) =>
        {
            var result = await shortUrlService.CreateAsync(request, cancellationToken);

            return result.Status switch
            {
                CreateShortUrlStatus.Created => TypedResults.Created(
                    $"/api/short-urls/{result.Entity!.Id}",
                    shortUrlService.ToResponse(result.Entity, wasReused: false)),
                CreateShortUrlStatus.Reused => TypedResults.Ok(
                    shortUrlService.ToResponse(result.Entity!, wasReused: true)),
                CreateShortUrlStatus.ValidationError => TypedResults.ValidationProblem(
                    CreateValidationProblem(result.ErrorField!, result.ErrorMessage!)),
                CreateShortUrlStatus.CollisionFailure => TypedResults.Conflict(
                    new ProblemDetails
                    {
                        Title = "Short code generation conflict",
                        Detail = result.ErrorMessage,
                        Status = StatusCodes.Status409Conflict
                    }),
                _ => TypedResults.Problem("An unexpected creation outcome was returned.")
            };
        });

        api.MapGet("/short-urls/{id:guid}", async Task<IResult> (
            Guid id,
            ShortUrlService shortUrlService,
            CancellationToken cancellationToken) =>
        {
            var entity = await shortUrlService.GetByIdAsync(id, cancellationToken);
            return entity is null
                ? TypedResults.NotFound()
                : TypedResults.Ok(shortUrlService.ToResponse(entity, wasReused: false));
        });

        api.MapDelete("/short-urls/{id:guid}", async Task<IResult> (Guid id, ShortUrlService shortUrlService, CancellationToken cancellationToken) =>
        {
            var deleted = await shortUrlService.DeleteAsync(id, cancellationToken);
            return deleted ? TypedResults.NoContent() : TypedResults.NotFound();
        });

        api.MapPost("/qr-codes", IResult (CreateQrCodeRequest request, QrCodeService qrCodeService) =>
        {
            if (!ShortLinkNormalizer.TryNormalizeUrl(request.Url, out var normalizedUrl))
            {
                return TypedResults.ValidationProblem(
                    CreateValidationProblem("url", "The url field must contain a valid absolute HTTP or HTTPS URL."));
            }

            var png = qrCodeService.GeneratePng(normalizedUrl);
            var fileName = $"shortly-qr-{DateTime.UtcNow:yyyyMMddHHmmss}.png";
            return TypedResults.File(png, "image/png", fileName);
        });

        app.MapGet("/c/{shortCode}", async Task<IResult> (
            string shortCode,
            HttpContext httpContext,
            ShortUrlService shortUrlService,
            CancellationToken cancellationToken) =>
        {
            var originalUrl = await shortUrlService.ResolveAsync(
                shortCode,
                httpContext.Connection.RemoteIpAddress?.ToString(),
                httpContext.Request.Headers.UserAgent.ToString(),
                httpContext.Request.Headers.Referer.ToString(),
                cancellationToken);

            return originalUrl is null
                ? TypedResults.NotFound()
                : TypedResults.Redirect(originalUrl);
        });

        await app.RunAsync();
    }

    private static async Task ApplyDatabaseMigrationsAndSeedAsync(WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ShortlyDbContext>();
        await dbContext.Database.MigrateAsync();

        var seeder = scope.ServiceProvider.GetRequiredService<DomainSeeder>();
        await seeder.SeedAsync();
    }

    private static Dictionary<string, string[]> CreateValidationProblem(string key, string message)
    {
        return new Dictionary<string, string[]>
        {
            [key] = [message]
        };
    }
}
