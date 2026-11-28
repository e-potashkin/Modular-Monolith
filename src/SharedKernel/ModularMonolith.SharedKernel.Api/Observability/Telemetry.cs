using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Logs;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;

namespace ModularMonolith.SharedKernel.Api.Observability;

/// <summary>
/// Structured logging and traces, exported over OTLP. Everything is driven by the standard
/// environment variables, so the destination is a deployment decision and no collector address is
/// compiled in: set <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> and the exporters light up, leave it unset
/// and the service logs to the console only.
/// </summary>
public static class Telemetry
{
    extension(IHostApplicationBuilder builder)
    {
        /// <summary>
        /// Replaces the logging stack with Serilog and, when an OTLP endpoint is configured, adds
        /// traces for the incoming request, outbound HTTP and PostgreSQL, plus log export.
        /// </summary>
        /// <param name="serviceName">The name this service reports as.</param>
        /// <returns>The same builder, for chaining.</returns>
        public IHostApplicationBuilder AddTelemetry(string serviceName)
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);

            // Serilog reads its sinks and levels from the Serilog section, so a deployment changes
            // them without a rebuild.
            builder.Services.AddSerilog((services, logger) =>
            {
                logger.ReadFrom.Configuration(builder.Configuration)
                    .ReadFrom.Services(services)
                    .Enrich.FromLogContext();

                // The console is the floor, added only when configuration declares no sink of its
                // own. Adding it unconditionally would print every line twice.
                if (!builder.Configuration.GetSection("Serilog:WriteTo").GetChildren().Any())
                {
                    logger.WriteTo.Console();
                }
            });

            var otlpEndpoint = builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];
            if (string.IsNullOrWhiteSpace(otlpEndpoint))
            {
                return builder;
            }

            var resource = ResourceBuilder.CreateDefault().AddService(serviceName);

            builder.Logging.AddOpenTelemetry(options =>
            {
                options.SetResourceBuilder(resource);
                options.IncludeFormattedMessage = true;
                options.IncludeScopes = true;
                options.AddOtlpExporter();
            });

            // The probes are polled constantly and say nothing about a business operation, so they
            // are not worth a span each.
            static bool IsNotAProbe(HttpContext context) =>
                !context.Request.Path.StartsWithSegments("/health");

            // Npgsql publishes its activities under this source name. Naming the source directly
            // avoids the AddNpgsql extension, whose name collides with the EF Core one.
            const string NpgsqlActivitySource = "Npgsql";

            builder.Services.AddOpenTelemetry()
                .ConfigureResource(r => r.AddService(serviceName))
                .WithTracing(tracing => tracing
                    .AddAspNetCoreInstrumentation(options => options.Filter = IsNotAProbe)
                    .AddHttpClientInstrumentation()
                    .AddSource(NpgsqlActivitySource)
                    .AddOtlpExporter());

            return builder;
        }
    }
}
