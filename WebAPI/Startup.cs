using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Autofac;
using Business;
using Business.DependencyResolvers;
using Business.Extensions;
using Business.Hub;
using Business.Middlewares;
using Core.CrossCuttingConcerns.Logging.Serilog.Loggers;
using Core.Utilities.IoC;
using Core.Utilities.Messages;
using Core.Utilities.Security.Encyption;
using Core.Utilities.Security.Jwt;
using Core.Utilities.TaskScheduler.Hangfire;
using Core.Utilities.TaskScheduler.Hangfire.Models;
using Core.Utilities.Transformers;
using Hangfire;
using HangfireBasicAuthenticationFilter;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.Versioning;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Swashbuckle.AspNetCore.SwaggerUI;
using ConfigurationManager = Business.ConfigurationManager;

namespace WebAPI;

/// <summary>
///
/// </summary>
public partial class Startup : BusinessStartup
{
    /// <summary>
    /// Constructor of <c>Startup</c>
    /// </summary>
    /// <param name="configuration"></param>
    /// <param name="hostEnvironment"></param>
    public Startup(IConfiguration configuration, IHostEnvironment hostEnvironment)
        : base(configuration, hostEnvironment)
    {
    }


    /// <summary>
    /// This method gets called by the runtime. Use this method to add services to the container.
    /// </summary>
    /// <remarks>
    /// It is common to all configurations and must be called. Aspnet core does not call this method because there are other methods.
    /// </remarks>
    /// <param name="services"></param>
    public override void ConfigureServices(IServiceCollection services)
    {
        services.Configure<FormOptions>(options =>
        {
            options.MultipartBodyLengthLimit = 524288000; // 500MB 
        });

        services.AddControllers(options =>
        {
            options.Conventions.Add(new RouteTokenTransformerConvention(new SlugifyParameterTransformer()));
        }).AddJsonOptions(options =>
        {
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
            options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            options.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
        });

        services.AddHttpContextAccessor();

        services.AddApiVersioning(v =>
        {
            v.DefaultApiVersion = new ApiVersion(1, 0);
            v.AssumeDefaultVersionWhenUnspecified = true;
            v.ReportApiVersions = true;
            v.ApiVersionReader = new HeaderApiVersionReader("x-tulpar-software-api-version");
        });

        services.AddSignalR().AddJsonProtocol(options =>
        {
            options.PayloadSerializerOptions.Converters.Add(
                new JsonStringEnumConverter());
        });

        services.AddCors(options =>
        {
            options.AddPolicy(
                "AllowOrigin",
                builder => builder.SetIsOriginAllowed(_ => true).AllowAnyMethod().AllowAnyHeader().AllowCredentials());
        });

        var tokenOptions = Configuration.GetSection("TokenOptions").Get<TokenOptions>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidIssuer = tokenOptions.Issuer,
                    ValidAudience = tokenOptions.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = SecurityKeyHelper.CreateSecurityKey(tokenOptions.SecurityKey),
                    ClockSkew = TimeSpan.Zero
                };


                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        var path = context.HttpContext.Request.Path;

                        if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hub/tulpar-app"))
                            context.Token = accessToken;

                        return Task.CompletedTask;
                    }
                };
            });
        services.AddOpenApi(SwaggerMessages.Version, options =>
        {
            options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
            options.AddOperationTransformer<AuthorizationOperationTransformer>();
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

            options.OnRejected = async (context, token) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = "60";
                await context.HttpContext.Response.WriteAsync(
                    "Too many requests. Please try again later.", token);
            };
        });


        base.ConfigureServices(services);
    }


    /// <summary>
    /// This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
    /// </summary>
    /// <param name="app"></param>
    /// <param name="env"></param>
    public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
    {
        // VERY IMPORTANT. Since we removed the build from AddDependencyResolvers, let's set the Service provider manually.
        // By the way, we can construct with DI by taking type to avoid calling static methods in aspects.
        ServiceTool.ServiceProvider = app.ApplicationServices;

        var configurationManager = app.ApplicationServices.GetService<ConfigurationManager>();
        switch (configurationManager.Mode)
        {
            case ApplicationMode.Development:
                break;
            case ApplicationMode.Profiling:
            case ApplicationMode.Staging:
                break;
            case ApplicationMode.Production:
                break;
        }

        var httpContextAccessor = ServiceTool.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        LoggingServiceLocator.Initialize(httpContextAccessor);

        app.UseDeveloperExceptionPage();

        app.ConfigureCustomExceptionMiddleware();
        app.UseMiddleware<SecurityBlockMiddleware>();
        app.UseMiddleware<Fail2BanMiddleware>();

        app.UseSwagger(c => { c.RouteTemplate = "doc/{documentName}/swagger.json"; });
        app.UseSwaggerUI(c =>
        {
            c.RoutePrefix = "doc";
            c.SwaggerEndpoint("/doc/v1/swagger.json", "Tulpar Software Starter");
            c.DocExpansion(DocExpansion.None);
            c.ConfigObject.AdditionalItems.Add("persistAuthorization", true);
        });

        app.UseCors("AllowOrigin");

        app.UseHttpsRedirection();

        app.UseRouting();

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

        var mediaPath = Path.Combine(Directory.GetCurrentDirectory(), "media");
        if (!Directory.Exists(mediaPath)) Directory.CreateDirectory(mediaPath);

        app.UseStaticFiles();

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

            AddRecurringJobs();
        }
 
        app.UseEndpoints(endpoints =>
        {
            endpoints.MapOpenApi();
            endpoints.MapScalarApiReference();

            endpoints.MapControllers();
            endpoints.MapHub<TulparHub>("/hub/tulpar-app");
        });
    }

    /// <summary>
    ///
    /// </summary>
    /// <param name="builder"></param>
    public void ConfigureContainer(ContainerBuilder builder)
    {
        builder.RegisterModule(new AutofacBusinessModule(new ConfigurationManager(Configuration, HostEnvironment)));
    }

    private void AddRecurringJobs()
    {
        var recurringJobService = ServiceTool.ServiceProvider.GetRequiredService<IRecurringJobService>();

        recurringJobService.AddOrUpdate<HangfireCleanupJob>(
            "cleanup-jobgraph",
            job => job.ExecuteAsync(),
            "0 3 * * *",
            TimeZoneInfo.Utc
        );
    }
}