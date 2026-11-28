using Microsoft.Extensions.Diagnostics.HealthChecks;
using ModularMonolith.SharedKernel.Api.HealthChecks;
using ModularMonolith.SharedKernel.Api.Hosting;
using ModularMonolith.SharedKernel.Api.Modules;
using ModularMonolith.SharedKernel.Api.Observability;
using ModularMonolith.SharedKernel.Application;
using ModularMonolith.SharedKernel.Infrastructure;
using ModularMonolith.SharedKernel.Infrastructure.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

// Serilog for structured logs, and traces over OTLP when an endpoint is configured.
builder.AddTelemetry("ModularMonolith");

// Modules are discovered from the dependency manifest: every project library named *.Modules.*.
var moduleAssemblies = ModuleDiscovery.DiscoverAssemblies();

builder.Services.AddSharedApplication([.. moduleAssemblies]);
builder.Services.AddSharedInfrastructure(builder.Configuration);
builder.Services.AddModules(builder.Configuration, [.. moduleAssemblies]);
builder.Services.AddInfrastructureHealthChecks(builder.Configuration);

// Readiness must not pass while the host is still starting, or an instance joins the
// load balancer before it can serve.
builder.Services.AddHealthChecks()
    .AddCheck<ApplicationStartedHealthCheck>("started", tags: [InfrastructureHealthChecks.ReadyTag]);

builder.Services.AddAuthentication();
builder.Services.AddAuthorization();

var app = builder.Build();

// `dotnet run -- migrate` applies every module's migrations and exits. The pass itself lives in
// MigrationStartMode so this file stays a composition root.
if (MigrationStartMode.IsRequested(args))
{
    Environment.ExitCode = await MigrationStartMode.RunAsync(app).ConfigureAwait(false);
    return;
}

// Serving needs at least one module; the migration pass above is exempt.
ModuleRegistry.EnsureAnyModuleRegistered(app.Services);

app.UseAuthentication();
app.UseAuthorization();

// Liveness: the process is up. Readiness: every external dependency answers.
app.MapHealthChecks("/health", new() { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new()
{
    Predicate = check => check.Tags.Contains(InfrastructureHealthChecks.ReadyTag),
}).AllowAnonymous();

app.MapControllers();

await app.RunAsync().ConfigureAwait(false);

/// <summary>Exposed so the integration tests can boot this host in memory.</summary>
public partial class Program;
