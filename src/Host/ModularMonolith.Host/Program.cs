using ModularMonolith.Host;
using ModularMonolith.SharedKernel.Api.Hosting;
using ModularMonolith.SharedKernel.Api.Modules;
using ModularMonolith.SharedKernel.Api.Observability;
using ModularMonolith.SharedKernel.Infrastructure.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

// Serilog for structured logs, and traces over OTLP when an endpoint is configured.
builder.AddTelemetry("ModularMonolith");

// Modules are discovered from the dependency manifest: every project library named *.Modules.*.
var moduleAssemblies = ModuleDiscovery.DiscoverAssemblies();

builder.Services.AddHostServices(builder.Configuration, moduleAssemblies);

var app = builder.Build();

// `dotnet run -- migrate` applies every module's migrations and exits, instead of serving. The
// pass itself lives in MigrationStartMode so this file stays a composition root.
if (MigrationStartMode.IsRequested(args))
{
    Environment.ExitCode = await MigrationStartMode.RunAsync(app).ConfigureAwait(false);
    return;
}

// Serving needs at least one module; the migration pass above is exempt.
ModuleRegistry.EnsureAnyModuleRegistered(app.Services);

// First, so it answers for everything behind it, authorization included.
app.UseExceptionHandler();

// Off unless configuration turns it on, because the document tells a caller every route. It is
// served ahead of authorization, so turning it on makes it public.
if (app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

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
