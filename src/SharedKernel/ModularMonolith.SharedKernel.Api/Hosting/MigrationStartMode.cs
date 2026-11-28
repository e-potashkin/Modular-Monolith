using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModularMonolith.SharedKernel.Infrastructure.Migrations;

namespace ModularMonolith.SharedKernel.Api.Hosting;

/// <summary>
/// The host's migration start mode: <c>-- migrate</c> applies every module's migrations and exits
/// instead of serving. It is a start mode of the host rather than a separate project, so the pass
/// reuses the host's configuration and logging. In an orchestrator it runs as a job before the
/// rollout.
/// </summary>
public static class MigrationStartMode
{
    /// <summary>The argument that selects the migration pass.</summary>
    public const string Argument = "migrate";

    /// <summary>Tells whether the start arguments ask for the migration pass, in any casing.</summary>
    /// <param name="args">The command-line arguments of the host.</param>
    /// <returns><see langword="true"/> when any argument is <c>migrate</c>.</returns>
    public static bool IsRequested(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return args.Contains(Argument, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Runs the pass and reports what happened. A pass with any failed target returns a non-zero
    /// code so the deployment fails loudly, even though the healthy targets were applied.
    /// </summary>
    /// <param name="host">The built host, for its services and its logging.</param>
    /// <param name="cancellationToken">Observed while the pass runs.</param>
    /// <returns>The process exit code: 0 when every target migrated, 1 otherwise.</returns>
    public static async Task<int> RunAsync(IHost host, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(host);

        var runner = host.Services.GetRequiredService<MigrationRunner>();
        var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(MigrationStartMode));

        var result = await runner.RunAsync(cancellationToken).ConfigureAwait(false);

        foreach (var failure in result.Failed)
        {
            logger.LogError("{Target} did not migrate. {Message}", failure.Target, failure.Message);
        }

        logger.LogInformation(
            "Migration pass complete. Succeeded: {Succeeded}. Failed: {Failed}.",
            result.Succeeded.Count,
            result.Failed.Count);

        return result.IsComplete ? 0 : 1;
    }
}
