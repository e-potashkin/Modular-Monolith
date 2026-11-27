using Microsoft.Extensions.Diagnostics.HealthChecks;
using ModularMonolith.SharedKernel.Api.Modules;
using ModularMonolith.SharedKernel.Application;
using ModularMonolith.SharedKernel.Infrastructure;
using ModularMonolith.SharedKernel.Infrastructure.HealthChecks;
using ModularMonolith.SharedKernel.Infrastructure.Migrations;

var builder = WebApplication.CreateBuilder(args);

// Modules live in src/Modules and are passed explicitly; nothing registers itself by accident.
// The array is empty until the first example module exists.
System.Reflection.Assembly[] moduleAssemblies = [];

builder.Services.AddSharedApplication(moduleAssemblies);
builder.Services.AddSharedInfrastructure(builder.Configuration);
builder.Services.AddModules(builder.Configuration, moduleAssemblies);
builder.Services.AddInfrastructureHealthChecks(builder.Configuration);

builder.Services.AddAuthentication();
builder.Services.AddAuthorization();

var app = builder.Build();

// `dotnet run -- migrate` applies every module's migrations to every tenant database and exits.
// It is a start mode of this host rather than a separate project, so the runner reuses the host's
// configuration, logging and tenant registry. In Kubernetes it runs as a Job before the rollout.
if (args.Contains("migrate", StringComparer.OrdinalIgnoreCase))
{
    var runner = app.Services.GetRequiredService<MigrationRunner>();
    var result = await runner.RunAsync().ConfigureAwait(false);

    foreach (var failure in result.Failed)
    {
        app.Logger.LogError(
            "Tenant {TenantId} did not migrate: {Target} failed. {Message}",
            failure.TenantId,
            failure.Target,
            failure.Message);
    }

    app.Logger.LogInformation(
        "Migration pass complete. Succeeded: {Succeeded}. Failed: {Failed}.",
        result.Succeeded.Count,
        result.Failed.Count);

    // A pass with any failed tenant exits non-zero so the deployment fails loudly, even though
    // the healthy tenants were migrated.
    Environment.ExitCode = result.IsComplete ? 0 : 1;
    return;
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
