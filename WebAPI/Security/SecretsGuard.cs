using System.Collections.Generic;
using System.Text;
using Core.Utilities.TaskScheduler.Hangfire.Models;
using Microsoft.Extensions.Configuration;

namespace WebAPI.Security;

/// <summary>Stops a deployment that would run without secrets or with the ones in this repository.</summary>
public static class SecretsGuard
{
    private const string DevelopmentKeyPrefix = "local-development-only";

    public static List<string> Problems(IConfiguration configuration)
    {
        var problems = new List<string>();

        foreach (var name in new[] { "TokenOptions:SecurityKey", "Encryption:Key" })
        {
            var key = configuration[name] ?? "";
            if (Encoding.UTF8.GetByteCount(key) < 32 || key.StartsWith(DevelopmentKeyPrefix))
                problems.Add($"{name.Replace(":", "__")} must be a random value of at least 32 characters " +
                             "(openssl rand -base64 48).");
        }

        if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("Postgres")))
            problems.Add("ConnectionStrings__Postgres is empty.");

        var jobs = configuration.GetSection("TaskSchedulerOptions").Get<TaskSchedulerConfig>();
        if (jobs is { Enabled: true } &&
            (string.IsNullOrWhiteSpace(jobs.Username) || string.IsNullOrWhiteSpace(jobs.Password)))
            problems.Add("TaskSchedulerOptions__Username and __Password protect the job dashboard and are empty.");

        return problems;
    }
}
