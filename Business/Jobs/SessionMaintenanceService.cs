using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Business.Hub;
using Core.Enums;
using Core.Utilities.Security.Jwt;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Business.Jobs;

/// <summary>
/// Closes hub connections whose session has ended, and deletes expired sessions. Requests check their session every
/// time, but an open connection is only checked when it is made. Independent of Hangfire, which is optional.
/// </summary>
public class SessionMaintenanceService(
    IServiceScopeFactory scopes,
    HubConnections connections,
    ILogger<SessionMaintenanceService> logger) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var nextCleanup = DateTime.UtcNow;
        using var timer = new PeriodicTimer(CheckInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
            try
            {
                await CloseEndedConnectionsAsync(stoppingToken);
                if (DateTime.UtcNow < nextCleanup) continue;
                await DeleteExpiredSessionsAsync(stoppingToken);
                nextCleanup = DateTime.UtcNow + CleanupInterval;
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(e, "Session maintenance failed; it runs again in {Interval}.", CheckInterval);
            }
    }

    public async Task CloseEndedConnectionsAsync(CancellationToken cancellationToken)
    {
        var open = connections.All()
            .ToLookup(x => Guid.Parse(x.User!.FindFirst(TokenClaims.SessionId)!.Value));
        if (open.Count == 0) return;

        var ids = open.Select(x => x.Key).ToList();
        using var scope = scopes.CreateScope();
        var valid = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Sessions
            .Where(x => ids.Contains(x.Id) && x.RevokedAt == null && x.ExpiresAt > DateTime.UtcNow &&
                        x.Account.AccountStatus == AccountStatus.Active)
            .Select(x => x.Id).ToListAsync(cancellationToken);

        foreach (var connection in ids.Except(valid).SelectMany(id => open[id])) connection.Abort();
    }

    public async Task DeleteExpiredSessionsAsync(CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Sessions.IgnoreQueryFilters()
            .Where(x => x.ExpiresAt < DateTime.UtcNow).ExecuteDeleteAsync(cancellationToken);
    }
}
