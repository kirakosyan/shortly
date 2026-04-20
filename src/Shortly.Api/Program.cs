using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;
using Shortly.Api.Contracts;
using Shortly.Api.Data;
using Shortly.Api.Options;
using Shortly.Api.Security;
using Shortly.Api.Services;

namespace Shortly.Api;

public class Program
{
    private const string AzureAdScheme = "AzureAd";
    private const string PortalAuthenticationScheme = "PortalAuth";

    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddProblemDetails();
        builder.Services.AddHttpContextAccessor();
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
            .ValidateOnStart();

        builder.Services
            .AddOptions<PortalAuthenticationOptions>()
            .Bind(builder.Configuration.GetSection(PortalAuthenticationOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(
                options => !builder.Environment.IsProduction() || !options.BypassAuthentication,
                "Authentication bypass is not allowed in Production.")
            .Validate(
                options => options.BypassAuthentication ||
                           (!string.IsNullOrWhiteSpace(options.AzureAd.TenantId) &&
                            !string.IsNullOrWhiteSpace(options.AzureAd.ClientId)),
                "Azure AD TenantId and ClientId must be configured when authentication bypass is disabled.")
            .ValidateOnStart();

        ConfigureAuthentication(builder);
        builder.Services.AddAuthorization();
        builder.Services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-XSRF-TOKEN";
            options.Cookie.Name = "shortly-xsrf";
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            options.Cookie.HttpOnly = true;
        });

        builder.Services.AddSingleton<ShortCodeGenerator>();
        builder.Services.AddSingleton<ShortCodeValidator>();
        builder.Services.AddSingleton<QrCodeService>();
        builder.Services.AddScoped<CurrentUserAccessor>();
        builder.Services.AddScoped<DomainSeeder>();
        builder.Services.AddScoped<DomainService>();
        builder.Services.AddScoped<ShortUrlService>();
        builder.Services.AddScoped<AnalyticsService>();

        var app = builder.Build();

        await ApplyDatabaseMigrationsAndSeedAsync(app);

        if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
        {
            app.UseDeveloperExceptionPage();
        }
        else
        {
            app.UseExceptionHandler();
        }

        app.UseStaticFiles();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapGet("/access-denied", () => TypedResults.Problem(
            title: "Access denied",
            detail: "You are signed in, but this action is not allowed.",
            statusCode: StatusCodes.Status403Forbidden));

        app.MapGet("/", [Authorize] (
            HttpContext httpContext,
            IWebHostEnvironment environment,
            IAntiforgery antiforgery) =>
        {
            var tokens = antiforgery.GetAndStoreTokens(httpContext);
            httpContext.Response.Cookies.Append(
                "XSRF-TOKEN",
                tokens.RequestToken!,
                new CookieOptions
                {
                    HttpOnly = false,
                    SameSite = SameSiteMode.Strict,
                    Secure = httpContext.Request.IsHttps,
                    Path = "/"
                });

            var portalPath = Path.Combine(environment.ContentRootPath, "Portal", "index.html");
            return TypedResults.PhysicalFile(portalPath, "text/html; charset=utf-8");
        });

        app.MapGet("/sign-in", IResult (HttpContext httpContext, IOptions<PortalAuthenticationOptions> authenticationOptions) =>
        {
            var returnUrl = NormalizeReturnUrl(httpContext.Request.Query["returnUrl"]);
            if (authenticationOptions.Value.BypassAuthentication)
            {
                return Results.LocalRedirect(returnUrl);
            }

            return Results.Challenge(
                new AuthenticationProperties
                {
                    RedirectUri = returnUrl
                },
                [AzureAdScheme]);
        });

        app.MapPost("/sign-out", [Authorize] IResult (IOptions<PortalAuthenticationOptions> authenticationOptions) =>
        {
            if (authenticationOptions.Value.BypassAuthentication)
            {
                return Results.NoContent();
            }

            return Results.SignOut(
                new AuthenticationProperties
                {
                    RedirectUri = "/"
                },
                [CookieAuthenticationDefaults.AuthenticationScheme, AzureAdScheme]);
        });

        var api = app.MapGroup("/api");

        api.MapGet("/health", () => TypedResults.Ok(new
        {
            Service = "Shortly.Api",
            Status = "ok",
            Phase = "Phase2"
        }));

        var protectedApi = api.MapGroup(string.Empty)
            .RequireAuthorization()
            .AddEndpointFilter(async (context, next) =>
            {
                var method = context.HttpContext.Request.Method;
                if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method))
                {
                    return await next(context);
                }

                var authenticationOptions = context.HttpContext.RequestServices
                    .GetRequiredService<IOptions<PortalAuthenticationOptions>>()
                    .Value;

                if (authenticationOptions.BypassAuthentication)
                {
                    return await next(context);
                }

                var antiforgeryService = context.HttpContext.RequestServices
                    .GetRequiredService<IAntiforgery>();

                try
                {
                    await antiforgeryService.ValidateRequestAsync(context.HttpContext);
                }
                catch (AntiforgeryValidationException)
                {
                    return TypedResults.Problem(
                        title: "Antiforgery validation failed",
                        detail: "The request could not be verified. Reload the portal and try again.",
                        statusCode: StatusCodes.Status400BadRequest);
                }

                return await next(context);
            });

        protectedApi.MapGet("/auth/me", (
            CurrentUserAccessor currentUserAccessor,
            IOptions<PortalAuthenticationOptions> authenticationOptions) =>
        {
            var currentUser = currentUserAccessor.GetRequired();
            return TypedResults.Ok(new AuthUserResponse(
                currentUser.ObjectId,
                currentUser.DisplayName,
                currentUser.Email,
                authenticationOptions.Value.BypassAuthentication));
        });

        protectedApi.MapGet("/domains", async (DomainService domainService, CancellationToken cancellationToken) =>
        {
            var domains = await domainService.GetActiveAsync(cancellationToken);
            return TypedResults.Ok(domains);
        });

        protectedApi.MapPost("/domains", async Task<IResult> (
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

        protectedApi.MapPut("/domains/{id:guid}", async Task<IResult> (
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

        protectedApi.MapDelete("/domains/{id:guid}", async Task<IResult> (
            Guid id,
            DomainService domainService,
            CancellationToken cancellationToken) =>
        {
            var result = await domainService.DeleteAsync(id, cancellationToken);

            return result.Status switch
            {
                DomainDeleteStatus.Deleted => TypedResults.NoContent(),
                DomainDeleteStatus.NotFound => TypedResults.NotFound(),
                DomainDeleteStatus.HasActiveShortUrls => TypedResults.Conflict(
                    new ProblemDetails
                    {
                        Title = "Domain delete conflict",
                        Detail = result.ErrorMessage,
                        Status = StatusCodes.Status409Conflict
                    }),
                _ => TypedResults.Problem("An unexpected domain delete outcome was returned.")
            };
        });

        protectedApi.MapPost("/short-urls", async Task<IResult> (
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

        protectedApi.MapGet("/short-urls/{id:guid}", async Task<IResult> (
            Guid id,
            ShortUrlService shortUrlService,
            CancellationToken cancellationToken) =>
        {
            var entity = await shortUrlService.GetByIdAsync(id, cancellationToken);
            return entity is null
                ? TypedResults.NotFound()
                : TypedResults.Ok(shortUrlService.ToResponse(entity, wasReused: false));
        });

        protectedApi.MapGet("/short-urls/{id:guid}/details", async Task<IResult> (
            Guid id,
            ShortUrlService shortUrlService,
            CancellationToken cancellationToken) =>
        {
            var details = await shortUrlService.GetDetailsAsync(id, cancellationToken);
            return details is null
                ? TypedResults.NotFound()
                : TypedResults.Ok(details);
        });

        protectedApi.MapDelete("/short-urls/{id:guid}", async Task<IResult> (
            Guid id,
            ShortUrlService shortUrlService,
            CancellationToken cancellationToken) =>
        {
            var deleted = await shortUrlService.DeleteAsync(id, cancellationToken);
            return deleted ? TypedResults.NoContent() : TypedResults.NotFound();
        });

        protectedApi.MapGet("/search/short-urls", async Task<IResult> (
            string? query,
            string? domain,
            DateOnly? from,
            DateOnly? to,
            int? page,
            int? take,
            AnalyticsService analyticsService,
            CancellationToken cancellationToken) =>
        {
            if (!TryNormalizeAnalyticsFilter(domain, from, to, page, take, out var normalizedDomain, out var fromUtc, out var toExclusiveUtc, out var normalizedPage, out var normalizedTake, out var validationError))
            {
                return TypedResults.ValidationProblem(CreateValidationProblem(validationError!.Value.Key, validationError.Value.Value));
            }

            var response = await analyticsService.SearchAsync(
                query,
                normalizedDomain,
                fromUtc,
                toExclusiveUtc,
                normalizedPage,
                normalizedTake,
                cancellationToken);

            return TypedResults.Ok(response);
        });

        protectedApi.MapGet("/dashboard", async Task<IResult> (
            string? domain,
            DateOnly? from,
            DateOnly? to,
            AnalyticsService analyticsService,
            CancellationToken cancellationToken) =>
        {
            if (!TryNormalizeAnalyticsFilter(domain, from, to, null, null, out var normalizedDomain, out var fromUtc, out var toExclusiveUtc, out _, out _, out var validationError))
            {
                return TypedResults.ValidationProblem(CreateValidationProblem(validationError!.Value.Key, validationError.Value.Value));
            }

            var response = await analyticsService.GetDashboardAsync(
                normalizedDomain,
                fromUtc,
                toExclusiveUtc,
                cancellationToken);

            return TypedResults.Ok(response);
        });

        protectedApi.MapPost("/qr-codes", IResult (CreateQrCodeRequest request, QrCodeService qrCodeService) =>
        {
            if (!ShortLinkNormalizer.TryNormalizeUrl(request.Url, out var normalizedUrl))
            {
                return TypedResults.ValidationProblem(
                    CreateValidationProblem("url", "The url field must contain a valid absolute HTTP or HTTPS URL."));
            }

            var png = qrCodeService.GeneratePng(normalizedUrl);
            var fileName = $"shortly-qr-{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.png";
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
                ResolveClientIp(httpContext),
                httpContext.Request.Headers.UserAgent.ToString(),
                httpContext.Request.Headers.Referer.ToString(),
                httpContext.Request.Headers.AcceptLanguage.ToString(),
                cancellationToken);

            return originalUrl is null
                ? TypedResults.NotFound()
                : TypedResults.Redirect(originalUrl);
        });

        await app.RunAsync();
    }

    private static void ConfigureAuthentication(WebApplicationBuilder builder)
    {
        var azureAdOptions =
            builder.Configuration.GetSection($"{PortalAuthenticationOptions.SectionName}:AzureAd").Get<AzureAdAuthenticationOptions>()
            ?? new AzureAdAuthenticationOptions();
        var tenantId = string.IsNullOrWhiteSpace(azureAdOptions.TenantId) ? "common" : azureAdOptions.TenantId;
        var clientId = string.IsNullOrWhiteSpace(azureAdOptions.ClientId) ? "placeholder-client-id" : azureAdOptions.ClientId;

        builder.Services
            .AddAuthentication(options =>
            {
                options.DefaultScheme = PortalAuthenticationScheme;
                options.DefaultChallengeScheme = PortalAuthenticationScheme;
            })
            .AddPolicyScheme(PortalAuthenticationScheme, PortalAuthenticationScheme, options =>
            {
                options.ForwardDefaultSelector = context =>
                {
                    var authenticationOptions = context.RequestServices
                        .GetRequiredService<IOptionsMonitor<PortalAuthenticationOptions>>()
                        .CurrentValue;

                    return authenticationOptions.BypassAuthentication
                        ? TestBypassAuthenticationHandler.SchemeName
                        : CookieAuthenticationDefaults.AuthenticationScheme;
                };
            })
            .AddScheme<AuthenticationSchemeOptions, TestBypassAuthenticationHandler>(
                TestBypassAuthenticationHandler.SchemeName,
                _ => { })
            .AddCookie(options =>
            {
                options.LoginPath = "/sign-in";
                options.AccessDeniedPath = "/access-denied";
                options.Events = new CookieAuthenticationEvents
                {
                    OnRedirectToLogin = context => HandleCookieRedirectAsync(context, StatusCodes.Status401Unauthorized),
                    OnRedirectToAccessDenied = context => HandleCookieRedirectAsync(context, StatusCodes.Status403Forbidden)
                };
            })
            .AddOpenIdConnect(AzureAdScheme, options =>
            {
                options.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.Authority = $"{azureAdOptions.Instance.TrimEnd('/')}/{tenantId}/v2.0";
                options.ClientId = clientId;
                options.ClientSecret = azureAdOptions.ClientSecret;
                options.CallbackPath = azureAdOptions.CallbackPath;
                options.ResponseType = "code";
                options.SaveTokens = true;
                options.GetClaimsFromUserInfoEndpoint = true;

                if (!options.Scope.Contains("openid", StringComparer.Ordinal))
                {
                    options.Scope.Add("openid");
                }

                if (!options.Scope.Contains("profile", StringComparer.Ordinal))
                {
                    options.Scope.Add("profile");
                }

                if (!options.Scope.Contains("email", StringComparer.Ordinal))
                {
                    options.Scope.Add("email");
                }

                options.TokenValidationParameters.NameClaimType = "name";
            });
    }

    private static async Task ApplyDatabaseMigrationsAndSeedAsync(WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ShortlyDbContext>();
        await dbContext.Database.MigrateAsync();

        var seeder = scope.ServiceProvider.GetRequiredService<DomainSeeder>();
        await seeder.SeedAsync();
    }

    private static Task HandleCookieRedirectAsync(RedirectContext<CookieAuthenticationOptions> context, int statusCode)
    {
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.StatusCode = statusCode;
            return Task.CompletedTask;
        }

        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    }

    private static string NormalizeReturnUrl(string? returnUrl)
    {
        return !string.IsNullOrWhiteSpace(returnUrl) && Uri.IsWellFormedUriString(returnUrl, UriKind.Relative)
            ? returnUrl
            : "/";
    }

    private static bool TryNormalizeAnalyticsFilter(
        string? domain,
        DateOnly? from,
        DateOnly? to,
        int? page,
        int? take,
        out string? normalizedDomain,
        out DateTimeOffset? fromUtc,
        out DateTimeOffset? toExclusiveUtc,
        out int normalizedPage,
        out int normalizedTake,
        out KeyValuePair<string, string>? validationError)
    {
        normalizedDomain = null;
        fromUtc = null;
        toExclusiveUtc = null;
        normalizedPage = page ?? 1;
        normalizedTake = take ?? 10;
        validationError = null;

        if (!string.IsNullOrWhiteSpace(domain))
        {
            if (!ShortLinkNormalizer.TryNormalizeDomain(domain, out normalizedDomain))
            {
                validationError = new KeyValuePair<string, string>(
                    "domain",
                    "The domain filter must contain a host or host:port value without a scheme.");
                return false;
            }
        }

        if (from is not null)
        {
            fromUtc = new DateTimeOffset(from.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        }

        if (to is not null)
        {
            toExclusiveUtc = new DateTimeOffset(to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        }

        if (from is not null && to is not null && from > to)
        {
            validationError = new KeyValuePair<string, string>(
                "to",
                "The end date must be on or after the start date.");
            return false;
        }

        if (take is not null && (take < 1 || take > 100))
        {
            validationError = new KeyValuePair<string, string>(
                "take",
                "The take parameter must be between 1 and 100.");
            return false;
        }

        if (page is not null && page < 1)
        {
            validationError = new KeyValuePair<string, string>(
                "page",
                "The page parameter must be 1 or greater.");
            return false;
        }

        return true;
    }

    private static Dictionary<string, string[]> CreateValidationProblem(string key, string message)
    {
        return new Dictionary<string, string[]>
        {
            [key] = [message]
        };
    }

    private static string? ResolveClientIp(HttpContext httpContext)
    {
        var headers = httpContext.Request.Headers;

        var candidateIp =
            ReadSingleHeaderValue(headers["CF-Connecting-IP"]) ??
            ReadForwardedForIp(headers["X-Forwarded-For"]) ??
            ReadForwardedHeaderIp(headers["Forwarded"]) ??
            ReadSingleHeaderValue(headers["X-Real-IP"]);

        return string.IsNullOrWhiteSpace(candidateIp)
            ? httpContext.Connection.RemoteIpAddress?.ToString()
            : candidateIp;
    }

    private static string? ReadSingleHeaderValue(string? headerValue)
    {
        if (string.IsNullOrWhiteSpace(headerValue))
        {
            return null;
        }

        return headerValue.Trim();
    }

    private static string? ReadForwardedForIp(string? headerValue)
    {
        if (string.IsNullOrWhiteSpace(headerValue))
        {
            return null;
        }

        return headerValue
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault();
    }

    private static string? ReadForwardedHeaderIp(string? headerValue)
    {
        if (string.IsNullOrWhiteSpace(headerValue))
        {
            return null;
        }

        foreach (var section in headerValue.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (!section.StartsWith("for=", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var candidate = section[4..].Trim('"');
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                return candidate;
            }
        }

        return null;
    }
}
