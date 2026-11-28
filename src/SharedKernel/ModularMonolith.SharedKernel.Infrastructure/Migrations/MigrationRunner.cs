using Microsoft.Extensions.Logging;

namespace ModularMonolith.SharedKernel.Infrastructure.Migrations;

/// <summary>
/// Applies every registered migration target to the service's database, in a fixed order: the
/// core schema first, then each module by its declared order.
/// </summary>
/// <param name="services">The root service provider, used to open a scope per target.</param>
/// <param name="targets">Every registered target.</param>
/// <param name="logger">Records progress and failures.</param>
public sealed class MigrationRunner(
    IServiceProvider services,
    IEnumerable<MigrationTarget> targets,
    ILogger<MigrationRunner> logger)
{
    /// <summary>Applies every target to the database, under the failure policy.</summary>
    /// <remarks>
    /// THE FAILURE POLICY. A failure with NO prior success is treated as systemic — a defective
    /// migration, an unreachable database — and stops the pass at once. A failure AFTER at least
    /// one target has succeeded is recorded, the pass continues with the remaining targets, and
    /// the caller exits non-zero with a per-target report.
    ///
    /// The heuristic is not classification. A systemic failure that happens to spare the first
    /// target will still be attempted against the rest.
    ///
    /// This policy assumes BACKWARD-COMPATIBLE migrations, because between a partial failure and
    /// its fix the database is mixed: some schemas on the new version, some on the old, one
    /// application version serving both. A migration that drops or renames a column breaks the
    /// schemas that have not migrated. Expand first, contract in a later release.
    /// </remarks>
    /// <param name="cancellationToken">Observed between targets.</param>
    /// <returns>Which targets were applied and which were not.</returns>
    /// <exception cref="SystemicMigrationFailureException">The first target failed.</exception>
    public async Task<MigrationPassResult> RunAsync(CancellationToken cancellationToken = default)
    {
        var ordered = targets
            .OrderBy(target => target.Order)
            .ThenBy(target => target.Name, StringComparer.Ordinal)
            .ToList();

        var succeeded = new List<string>();
        var failed = new List<MigrationFailure>();

        foreach (var target in ordered)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                logger.LogInformation("Migrating {Target}.", target.Name);
                await target.MigrateAsync(services, cancellationToken).ConfigureAwait(false);
                succeeded.Add(target.Name);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                if (succeeded.Count == 0)
                {
                    const string systemicMessage =
                        "Migrating {Target} failed as the first target. Treating this as systemic "
                        + "and stopping before any other target is touched.";

                    logger.LogCritical(ex, systemicMessage, target.Name);

                    throw new SystemicMigrationFailureException(target.Name, ex);
                }

                const string targetMessage =
                    "Migrating {Target} failed. {Succeeded} targets have already succeeded, so this "
                    + "is treated as a target-level failure and the pass continues.";

                logger.LogError(ex, targetMessage, target.Name, succeeded.Count);

                failed.Add(new MigrationFailure(target.Name, ex.Message));
            }
        }

        logger.LogInformation(
            "Migration pass finished. Succeeded: {Succeeded}. Failed: {Failed}.",
            succeeded.Count,
            failed.Count);

        return new MigrationPassResult(succeeded, failed);
    }
}
