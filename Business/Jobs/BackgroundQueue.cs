using System;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Core.Exceptions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Business.Jobs;

/// <summary>
/// Runs work after the response, one item at a time, each in its own scope.
/// ponytail: in memory, so a restart loses what is waiting. Use Hangfire for work that must not get lost.
/// </summary>
public class BackgroundQueue(IServiceScopeFactory scopes, ILogger<BackgroundQueue> logger) : BackgroundService
{
    private readonly Channel<Func<IServiceProvider, CancellationToken, Task>> _work =
        Channel.CreateBounded<Func<IServiceProvider, CancellationToken, Task>>(1000);

    public void Enqueue(Func<IServiceProvider, CancellationToken, Task> work)
    {
        if (!_work.Writer.TryWrite(work)) throw new ServiceUnavailableException();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var work in _work.Reader.ReadAllAsync(stoppingToken))
            try
            {
                using var scope = scopes.CreateScope();
                await work(scope.ServiceProvider, stoppingToken);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(e, "Background work failed.");
            }
    }
}
