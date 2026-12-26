using System.Text.RegularExpressions;
using Core.Constants;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace WebAPI;

/// <summary>
/// Traces, metrics and logs for any OpenTelemetry collector. Off until the standard OTEL_EXPORTER_OTLP_ENDPOINT
/// variable names one; the other OTEL_ variables (headers, protocol, sampler) work too.
/// </summary>
public static partial class Telemetry
{
    /// <summary>SQL is recorded without parameter values, and query strings in URLs are redacted.</summary>
    public static void AddTelemetry(this IServiceCollection services, IConfiguration configuration)
    {
        if (string.IsNullOrEmpty(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"])) return;

        services.AddOpenTelemetry()
            .ConfigureResource(resource =>
                resource.AddService(configuration["OTEL_SERVICE_NAME"] ?? GlobalConfig.ApplicationName))
            .WithTracing(tracing => tracing
                .AddAspNetCoreInstrumentation(options => options.Filter = context =>
                    context.Request.Path != "/live" && context.Request.Path != "/ready")
                .AddHttpClientInstrumentation(options => options.EnrichWithHttpRequestMessage = (activity, request) =>
                    activity.SetTag("url.full", TokenInPath().Replace(activity.GetTagItem("url.full") as string ?? "",
                        "/tokens/REDACTED")))
                .AddNpgsql())
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation()
                .AddMeter("Npgsql"))
            .WithLogging(null, options =>
            {
                options.IncludeFormattedMessage = true;
                options.IncludeScopes = true; // the correlation id
            })
            .UseOtlpExporter();
    }

    /// <summary>Google Play has the purchase token in the path.</summary>
    [GeneratedRegex("/tokens/[^/?]+")]
    private static partial Regex TokenInPath();
}
