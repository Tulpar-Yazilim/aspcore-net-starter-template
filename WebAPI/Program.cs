using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Business.Handlers.Accounts.Commands.CreateAccount;
using Core.Enums;
using DataAccess;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using WebAPI.Security;

namespace WebAPI;

/// <summary>
/// WebAPI.dll                          run the API
/// WebAPI.dll migrate                  apply database migrations and exit
/// WebAPI.dll create-admin [username]  create an admin (password from ADMIN_PASSWORD) and exit
/// </summary>
public static class Program
{
    /// <summary>Returns a non-zero exit code when the command failed.</summary>
    public static async Task<int> Main(string[] args)
    {
        var command = args.FirstOrDefault() is "migrate" or "create-admin" ? args[0] : null;
        using var host = CreateHostBuilder(command == null ? args : []).Build();

        // The build runs Main to generate openapi/v1.json: no secrets and no database there.
        if (Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider")
        {
            await host.RunAsync();
            return 0;
        }

        var configuration = host.Services.GetRequiredService<IConfiguration>();
        var development = host.Services.GetRequiredService<IHostEnvironment>().IsDevelopment();

        var problems = development ? [] : SecretsGuard.Problems(configuration);
        if (command != null) problems.RemoveAll(x => !x.StartsWith("ConnectionStrings")); // all a command needs
        if (problems.Count > 0)
        {
            await Console.Error.WriteLineAsync("Refusing to run:\n- " + string.Join("\n- ", problems));
            return 1;
        }

        // Elsewhere, run "migrate" as a deployment step: several instances may start at the same time.
        if (command == "migrate" || (development && command == null))
            using (var scope = host.Services.CreateScope())
                await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();

        if (command == "migrate") return 0;
        if (command == "create-admin") return await CreateAdminAsync(host.Services, args.ElementAtOrDefault(1));

        await host.RunAsync();
        return 0;
    }

    /// <summary>Also used by the tests.</summary>
    public static IHostBuilder CreateHostBuilder(string[] args) =>
        Host.CreateDefaultBuilder(args).ConfigureWebHostDefaults(web => web
            .UseKestrel(options => options.Limits.MaxRequestBodySize = 10 * 1024 * 1024)
            .UseStartup<Startup>());

    private static async Task<int> CreateAdminAsync(IServiceProvider services, string username)
    {
        var password = Environment.GetEnvironmentVariable("ADMIN_PASSWORD");
        var request = new CreateAccountCommandRequest
        {
            Username = username, Password = password, ConfirmPassword = password, AccountType = AccountType.Admin
        };

        // Bypasses the pipeline: [AdminOnly] cannot hold before the first admin exists.
        using var scope = services.CreateScope();
        try
        {
            await scope.ServiceProvider.GetRequiredService<IValidator<CreateAccountCommandRequest>>()
                .ValidateAndThrowAsync(request);
            await scope.ServiceProvider
                .GetRequiredService<IRequestHandler<CreateAccountCommandRequest, CreateAccountCommandResult>>()
                .Handle(request, default);
        }
        catch (Exception e) when (e is ValidationException or Core.Exceptions.AppException)
        {
            await Console.Error.WriteLineAsync(e.Message);
            return 1;
        }

        Console.WriteLine($"Admin '{username}' created.");
        return 0;
    }
}
