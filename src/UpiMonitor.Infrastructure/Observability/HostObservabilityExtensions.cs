using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;
using UpiMonitor.Infrastructure.Persistence;

namespace UpiMonitor.Infrastructure.Observability;

public static class HostObservabilityExtensions
{
    public const string ReadyTag = "ready";

    public static WebApplicationBuilder AddUpiMonitorHostDefaults(this WebApplicationBuilder builder, string applicationName)
    {
        ConfigureCloudRunPort(builder);

        builder.Host.UseSerilog((context, services, loggerConfiguration) =>
        {
            loggerConfiguration
                .ReadFrom.Configuration(context.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext()
                .Enrich.WithProperty("Application", applicationName)
                .Destructure.With<SensitiveDataDestructuringPolicy>()
                .WriteTo.Console(new CompactJsonFormatter());
        });

        builder.Services.AddProblemDetails(options =>
        {
            options.CustomizeProblemDetails = problemContext =>
            {
                problemContext.ProblemDetails.Extensions["traceId"] = problemContext.HttpContext.TraceIdentifier;
                if (problemContext.HttpContext.Items.TryGetValue(CorrelationIdMiddleware.ItemKey, out var correlationId)
                    && correlationId is string correlationIdValue)
                {
                    problemContext.ProblemDetails.Extensions["correlationId"] = correlationIdValue;
                }

                problemContext.ProblemDetails.Extensions.Remove("exception");
            };
        });

        builder.Services.AddHealthChecks()
            .AddDbContextCheck<AppDbContext>(
                name: "postgres",
                failureStatus: HealthStatus.Unhealthy,
                tags: [ReadyTag]);

        return builder;
    }

    public static WebApplication UseUpiMonitorHostDefaults(this WebApplication app)
    {
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseSerilogRequestLogging(options =>
        {
            options.GetLevel = (httpContext, _, exception) =>
            {
                if (exception is not null || httpContext.Response.StatusCode >= 500)
                {
                    return LogEventLevel.Error;
                }

                if (httpContext.Request.Path.StartsWithSegments("/health"))
                {
                    return LogEventLevel.Debug;
                }

                return LogEventLevel.Information;
            };
            options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
            {
                diagnosticContext.Set("RequestHost", httpContext.Request.Host.Value ?? string.Empty);
                diagnosticContext.Set("RequestScheme", httpContext.Request.Scheme);
                if (httpContext.Items.TryGetValue(CorrelationIdMiddleware.ItemKey, out var correlationId)
                    && correlationId is string correlationIdValue)
                {
                    diagnosticContext.Set("CorrelationId", correlationIdValue);
                }
            };
        });
        app.UseExceptionHandler();
        app.UseStatusCodePages();

        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = _ => false,
            ResponseWriter = HealthCheckResponseWriter.WriteAsync
        });
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains(ReadyTag),
            ResponseWriter = HealthCheckResponseWriter.WriteAsync
        });

        return app;
    }

    private static void ConfigureCloudRunPort(WebApplicationBuilder builder)
    {
        var port = Environment.GetEnvironmentVariable("PORT");
        if (!string.IsNullOrWhiteSpace(port))
        {
            builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
        }
    }
}
