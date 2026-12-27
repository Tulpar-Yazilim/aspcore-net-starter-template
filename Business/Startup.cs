using System;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Business.Adapters.SmsService;
using Business.Helpers;
using Business.Hub;
using Business.Jobs;
using Business.Pipeline;
using Business.Security;
using Core.Security;
//#if (UseElasticsearch)
using Core.Utilities.ElasticSearch;
//#endif
using Core.Utilities.Mail;
//#if (UseRabbitMq)
using Core.Utilities.MessageBrokers.RabbitMq;
//#endif
using Core.Utilities.Security.Jwt;
using Core.Utilities.TaskScheduler.Hangfire;
using Core.Utilities.TaskScheduler.Hangfire.Models;
using DataAccess;
using FluentValidation;
using Hangfire;
using Hangfire.InMemory;
using Hangfire.PostgreSql;
using Hangfire.SqlServer;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Business;

/// <summary>Everything below the web layer. WebAPI/Startup.cs derives from this and adds the HTTP concerns.</summary>
public class BusinessStartup(IConfiguration configuration, IHostEnvironment hostEnvironment)
{
    protected IConfiguration Configuration { get; } = configuration;

    protected IHostEnvironment HostEnvironment { get; } = hostEnvironment;

    public virtual void ConfigureServices(IServiceCollection services)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(Configuration.GetConnectionString("Postgres")));

        services.AddHttpContextAccessor();
        services.AddScoped<CurrentUser>();
        services.AddSingleton<JwtHelper>();
        services.AddScoped<SessionService>();
        services.AddScoped<CredentialService>();
        services.AddScoped<SecurityLog>();
        services.AddSingleton<SecretProtector>();
        services.AddScoped<AccountLinkService>();

        // In-memory by default. With a Redis connection string, instances share a second level through it.
        services.AddHybridCache();
        var redis = Configuration.GetConnectionString("Redis");
        if (!string.IsNullOrEmpty(redis))
            services.AddStackExchangeRedisCache(options => options.Configuration = redis);

        services.AddScoped<ILanguageHelper, LanguageHelper>();
        services.AddScoped<TranslationService>();
        services.AddScoped<MediaUrls>();
        services.AddScoped<ISignalRClientHelper, SignalRClientHelper>();
        services.AddSingleton<HubConnections>();
        services.AddSingleton<IUserIdProvider, UsernameProvider>();

        services.AddSingleton<BackgroundQueue>();
        services.AddHostedService(provider => provider.GetRequiredService<BackgroundQueue>());
        services.AddSingleton<SessionMaintenanceService>();
        services.AddHostedService(provider => provider.GetRequiredService<SessionMaintenanceService>());

        //#if (UseElasticsearch)
        services.AddTransient<IElasticSearch, ElasticSearchManager>();
        //#endif
        services.AddTransient<IMailService, MailManager>();
        //#if (UseRabbitMq)
        services.AddSingleton<IMessageBrokerHelper, MqQueueHelper>();
        //#endif
        services.AddTransient<ISmsService, SmsServiceManager>();
        //#if (UseNotifications)
        services.AddScoped<IFirebaseNotificationService, FirebaseNotificationService>();
        services.AddScoped<IExpoNotificationService, ExpoNotificationService>();
        //#endif
        //#if (UsePurchases)
        services.AddHttpClient<IApplePurchaseValidator, ApplePurchaseValidator>();
        services.AddScoped<IGooglePlayValidator, GooglePlayValidator>();
        //#endif

        AddHangfire(services);

        services.AddValidatorsFromAssembly(typeof(BusinessStartup).Assembly);
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(BusinessStartup).Assembly);
            // Order matters: authorization first, so validation errors tell an unauthorized caller nothing.
            cfg.AddOpenBehavior(typeof(AuthorizationBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        ValidatorOptions.Global.DisplayNameResolver = (_, memberInfo, _) => memberInfo
            ?.GetCustomAttribute<DisplayAttribute>()
            ?.GetName();
    }

    private void AddHangfire(IServiceCollection services)
    {
        var options = Configuration.GetSection("TaskSchedulerOptions").Get<TaskSchedulerConfig>();
        if (options is not { Enabled: true }) return;

        var connectionString = string.IsNullOrEmpty(options.ConnectionString)
            ? Configuration.GetConnectionString("Postgres")
            : options.ConnectionString;

        services.AddTransient<IJobService, HangfireJobService>();
        services.AddTransient<IRecurringJobService, HangfireRecurringJobService>();
        services.AddHangfire(config =>
        {
            config.SetDataCompatibilityLevel(CompatibilityLevel.Version_180);
            config.UseSimpleAssemblyNameTypeSerializer();
            config.UseRecommendedSerializerSettings();

            switch (options.StorageType?.ToLowerInvariant())
            {
                case "postgresql":
                    config.UsePostgreSqlStorage(c => c.UseNpgsqlConnection(connectionString));
                    break;
                case "mssql":
                    config.UseSqlServerStorage(options.ConnectionString,
                        new SqlServerStorageOptions { PrepareSchemaIfNecessary = true });
                    break;
                case "inmemory":
                    config.UseInMemoryStorage(new InMemoryStorageOptions());
                    break;
                default:
                    throw new InvalidOperationException(
                        "TaskSchedulerOptions:StorageType must be postgresql, mssql or inmemory.");
            }
        });
        services.AddHangfireServer();
    }
}
