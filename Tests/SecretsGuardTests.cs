using System.Collections.Generic;
using Microsoft.Extensions.Configuration;
using WebAPI.Security;
using Xunit;

namespace Tests;

public class SecretsGuardTests
{
    private const string GoodKey = "0123456789abcdef0123456789abcdef";

    [Theory]
    [InlineData(GoodKey, "Host=db", "false", "", 0)]
    [InlineData("short", "Host=db", "false", "", 1)]
    [InlineData("local-development-only-key-do-not-use-anywhere-else", "Host=db", "false", "", 1)]
    [InlineData(GoodKey, "", "false", "", 1)]
    [InlineData(GoodKey, "Host=db", "true", "", 1)]
    [InlineData(GoodKey, "Host=db", "true", "x", 0)]
    [InlineData(GoodKey, "Host=db", "false", "", 1, "")]
    [InlineData(GoodKey, "Host=db", "false", "", 1, "local-development-only-encryption-key-do-not-use")]
    public void Names_every_missing_secret(string key, string postgres, string jobs, string dashboard, int expected,
        string encryption = GoodKey)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string>
        {
            ["TokenOptions:SecurityKey"] = key,
            ["Encryption:Key"] = encryption,
            ["ConnectionStrings:Postgres"] = postgres,
            ["TaskSchedulerOptions:Enabled"] = jobs,
            ["TaskSchedulerOptions:Username"] = dashboard,
            ["TaskSchedulerOptions:Password"] = dashboard
        }).Build();

        Assert.Equal(expected, SecretsGuard.Problems(configuration).Count);
    }
}
