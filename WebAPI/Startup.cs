using System;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using System.Threading.Tasks;
using Business;
using Business.Hub;
using Business.Middlewares;
using Core.Utilities.Messages;
using Core.Utilities.Security.Encyption;
using Core.Utilities.Security.Jwt;
using Core.Utilities.TaskScheduler.Hangfire;
using Core.Utilities.TaskScheduler.Hangfire.Models;
using Core.Utilities.Transformers;
using Hangfire;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using WebAPI.Errors;
using WebAPI.Security;
using HangfireBasicAuthenticationFilter;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Asp.Versioning;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using WebAPI.OpenApi;

namespace WebAPI;

/// <summary>The HTTP layer: authentication, errors, limits and the middleware order.</summary>
public class Startup(IConfiguration configuration, IHostEnvironment hostEnvironment)
    : BusinessStartup(configuration, hostEnvironment)
{
    /// <summary>SignalR endpoint.</summary>
    public const string HubPath = "/hub/tulpar-app";

    /// <inheritdoc />
    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddControllers(options =>
        {
            options.Conventions.Add(new RouteTokenTransformerConvention(new SlugifyParameterTransformer()));
        }).AddJsonOptions(options => ConfigureJson(options.JsonSerializerOptions));
        // Used for error bodies and by the API document generator.
        services.ConfigureHttpJsonOptions(options =>
        {
            ConfigureJson(options.SerializerOptions);
            options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
        });

        services.Configure<ApiBehaviorOptions>(options =>
        {
            options.InvalidModelStateResponseFactory = context => new InvalidModelStateResult(context);
            options.SuppressMapClientErrors = true; // leave the body empty; UseStatusCodePages fills it
        });

        services.AddExceptionHandler<ApiExceptionHandler>();
        services.AddProblemDetails(); // UseExceptionHandler requires a fallback
        services.AddTelemetry(Configuration);
        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("postgres");

        // Trust X-Forwarded-For / X-Forwarded-Proto only from explicitly configured
        // reverse proxies (e.g. nginx/ingress). With no proxies configured the
        // middleware is a no-op and the direct connection IP is used.
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
            var knownProxies = Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [];
            foreach (var proxy in knownProxies)
                if (IPAddress.TryParse(proxy, out var ip))
                    options.KnownProxies.Add(ip);
        });

        services.AddApiVersioning(v =>
        {
            v.DefaultApiVersion = new ApiVersion(1, 0);
            v.AssumeDefaultVersionWhenUnspecified = true;
            v.ReportApiVersions = true;
            v.ApiVersionReader = new HeaderApiVersionReader("x-tulpar-software-api-version");
        })
        // Required for controller-based APIs: without AddMvc() the MVC integration
        // is never wired up, so the header above does not actually drive version
        // selection and ReportApiVersions emits no response headers.
        .AddMvc();

        services.AddSignalR().AddJsonProtocol(options =>
        {
            options.PayloadSerializerOptions.Converters.Add(
                new JsonStringEnumConverter());
        });

        // CORS: reflecting any origin together with AllowCredentials is a security
        // hole (any site could make credentialed cross-origin calls). Only allow
        // credentials for an explicit allow-list configured in "Cors:AllowedOrigins".
        // With no allow-list we fall back to any-origin WITHOUT credentials.
        var allowedOrigins = Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        string[] exposedHeaders = [CorrelationIdMiddleware.Header, "Retry-After"];
        services.AddCors(options =>
        {
            options.AddPolicy("AllowOrigin", builder =>
            {
                if (allowedOrigins.Length > 0)
                    builder.WithOrigins(allowedOrigins).AllowAnyMethod().AllowAnyHeader().AllowCredentials()
                        .WithExposedHeaders(exposedHeaders);
                else
                    builder.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader().WithExposedHeaders(exposedHeaders);
            });
        });

        var tokenOptions = Configuration.GetSection("TokenOptions").Get<TokenOptions>();

        services.AddScoped<SessionTokenEvents>();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.EventsType = typeof(SessionTokenEvents);
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidIssuer = tokenOptions.Issuer,
                    ValidAudience = tokenOptions.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = SecurityKeyHelper.CreateSecurityKey(tokenOptions.SecurityKey),
                    ClockSkew = TimeSpan.Zero,
                    NameClaimType = TokenClaims.Username,
                    RoleClaimType = TokenClaims.Role
                };

            });
        services.AddOpenApi(SwaggerMessages.Version, options =>
        {
            options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
            options.AddOperationTransformer<ResponseOperationTransformer>();
        });

        // Rate limiting (built-in). A permissive global limiter protects the whole
        // API from floods; the stricter "auth" policy throttles credential / OTP
        // endpoints to slow brute-force attempts. Partitioned per client IP.
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 100,
                        Window = TimeSpan.FromMinutes(1)
                    }));

            options.AddPolicy(RateLimitPolicies.Auth, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 10,
                        Window = TimeSpan.FromMinutes(1)
                    }));

            options.OnRejected = (context, _) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = "60";
                return ValueTask.CompletedTask; // UseStatusCodePages writes the body
            };
        });


        base.ConfigureServices(services);
    }


    public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
    {
        // Resolve the real client IP / scheme from proxy headers BEFORE any
        // middleware that depends on them (rate limiter, security block, logging).
        // Only proxies configured in "ForwardedHeaders:KnownProxies" are trusted,
        // so forwarded headers cannot be spoofed by arbitrary clients.
        app.UseForwardedHeaders();

        if (!env.IsDevelopment()) app.UseHsts();
        app.Use((context, next) =>
        {
            context.Response.OnStarting(() => // the exception handler clears headers that are set earlier
            {
                var headers = context.Response.Headers;
                headers.XContentTypeOptions = "nosniff";
                headers["Referrer-Policy"] = "no-referrer";
                headers.ContentSecurityPolicy = headers.ContentSecurityPolicy.Count > 0
                    ? headers.ContentSecurityPolicy // uploaded files have a stricter one
                    : "frame-ancestors 'none'";
                return Task.CompletedTask;
            });
            return next();
        });

        // Before everything that rejects requests: probes must work without HTTPS, a browser user agent or a quota.
        app.UseHealthChecks("/live", new HealthCheckOptions { Predicate = _ => false }); // the process responds
        app.UseHealthChecks("/ready"); // and reaches its database

        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseExceptionHandler();
        app.UseStatusCodePages(context => ApiProblem.WriteAsync(context.HttpContext));
        app.UseMiddleware<SecurityBlockMiddleware>();

        app.UseCors("AllowOrigin");

        app.UseHttpsRedirection();

        app.UseRouting();

        app.UseRateLimiter();

        app.UseAuthentication();

        app.UseAuthorization();

        // Make English your default language. It shouldn't change, according to the server.
        app.UseRequestLocalization(new RequestLocalizationOptions
        {
            DefaultRequestCulture = new RequestCulture("en-US")
        });

        var cultureInfo = new CultureInfo("en-US")
        {
            DateTimeFormat =
            {
                ShortTimePattern = "HH:mm"
            }
        };

        CultureInfo.DefaultThreadCurrentCulture = cultureInfo;
        CultureInfo.DefaultThreadCurrentUICulture = cultureInfo;

        // User-uploaded /media: the browser must not execute it (defence-in-depth for stored-content XSS).
        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = ctx =>
            {
                ctx.Context.Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
            }
        });

        var taskSchedulerConfig = Configuration.GetSection("TaskSchedulerOptions").Get<TaskSchedulerConfig>();
        if (taskSchedulerConfig.Enabled)
        {
            app.UseHangfireDashboard(taskSchedulerConfig.Path, new DashboardOptions
            {
                DashboardTitle = taskSchedulerConfig.Title,
                Authorization =
                [
                    new HangfireCustomBasicAuthenticationFilter
                    {
                        User = taskSchedulerConfig.Username,
                        Pass = taskSchedulerConfig.Password
                    }
                ]
            });

        }
 
        app.UseEndpoints(endpoints =>
        {
            if (env.IsDevelopment()) // elsewhere it would only show strangers what there is to attack
            {
                endpoints.MapOpenApi();
                endpoints.MapScalarApiReference();
            }

            endpoints.MapControllers();
            endpoints.MapHub<TulparHub>(HubPath, options => options.CloseOnAuthenticationExpiration = true);
        });
    }

    private static void ConfigureJson(JsonSerializerOptions options)
    {
        options.Converters.Add(new JsonStringEnumConverter());
        options.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
    }
}