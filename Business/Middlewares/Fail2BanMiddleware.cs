using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Business.Middlewares;

public sealed class Fail2BanMiddleware(
    RequestDelegate next)
{
    // 🔒 RATE LIMIT
    private const int REQUESTS_PER_SECOND = 5;
    private static readonly TimeSpan RATE_WINDOW = TimeSpan.FromSeconds(1);

    // 🔥 FAIL2BAN
    private const int MAX_VIOLATIONS = 3;
    private static readonly TimeSpan BAN_DURATION = TimeSpan.FromDays(7);

    private static readonly ConcurrentDictionary<string, RateEntry> RateCache = new();
    private static readonly ConcurrentDictionary<string, BanEntry> BanCache = new();

    public async Task InvokeAsync(HttpContext context)
    {
        var ip = context.Connection.RemoteIpAddress?.ToString();

        if (string.IsNullOrEmpty(ip))
        {
            await next(context);
            return;
        }

        // 🚫 BAN CONTROL
        if (BanCache.TryGetValue(ip, out var ban))
        {
            if (DateTime.UtcNow < ban.BannedUntil)
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
 
            BanCache.TryRemove(ip, out _);
        }
 
        // 🚦 RATE LIMIT
        var key = $"{ip}:{context.Request.Path}";
        var now = DateTime.UtcNow;

        var rate = RateCache.GetOrAdd(key, _ => new RateEntry(now));

        lock (rate)
        {
            if (now - rate.WindowStart >= RATE_WINDOW)
            {
                rate.WindowStart = now;
                rate.Count = 0;
            }

            rate.Count++;

            if (rate.Count > REQUESTS_PER_SECOND)
            {
                HandleViolation(ip);
                context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.Response.Headers.RetryAfter = "1";
                return;
            }
        }

        await next(context);
    }

    private void HandleViolation(string ip)
    {
        var violation = BanCache.GetOrAdd(ip, _ => new BanEntry());

        lock (violation)
        {
            violation.ViolationCount++;

            if (violation.ViolationCount >= MAX_VIOLATIONS)
            {
                violation.BannedUntil = DateTime.UtcNow.Add(BAN_DURATION); 
            }
        }
    }
 
    // 🧱 Rate cache
    private sealed class RateEntry(DateTime windowStart)
    {
        public DateTime WindowStart { get; set; } = windowStart;
        public int Count { get; set; } = 0;
    }

    // 🔥 Ban cache
    private sealed class BanEntry
    {
        public int ViolationCount { get; set; }
        public DateTime BannedUntil { get; set; }
    }
}