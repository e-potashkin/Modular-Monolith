using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;

namespace ModularMonolith.SharedKernel.Infrastructure.Migrations;

/// <summary>
/// One context the migration runner must apply, and where it belongs. Modules add themselves by
/// registering a target, so the runner never needs to know which modules exist.
/// </summary>
/// <param name="Name">The target's name, used in logs — a module name, or "core".</param>
/// <param name="Order">Ascending; the core schema uses 0 so it is applied before any module.</param>
/// <param name="MigrateAsync">Applies the target's migrations against one tenant's database.</param>
public sealed record MigrationTarget(
    string Name,
    int Order,
    Func<IServiceProvider, string, CancellationToken, Task> MigrateAsync);

/// <summary>Registers migration targets.</summary>
public static class MigrationTargetExtensions
{
    /// <summary>
    /// Registers a context so the migration runner applies it to every tenant database.
    /// </summary>
    /// <typeparam name="TContext">The context to migrate.</typeparam>
    /// <param name="services">The service collection to add to.</param>
    /// <param name="name">The target's name, normally the module's name.</param>
    /// <param name="order">Ascending; the core schema is 0, modules are 1 or more.</param>
    /// <returns>The same service collection, for chaining.</returns>
    public static IServiceCollection AddMigrationTarget<TContext>(
        this IServiceCollection services,
        string name,
        int order)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        services.AddSingleton(new MigrationTarget(
            name,
            order,
            static async (provider, connectionString, cancellationToken) =>
            {
                await using var scope = provider.CreateAsyncScope();
                var factory = scope.ServiceProvider
                    .GetRequiredService<ITenantDbContextFactory<TContext>>();
                await using var context = factory.Create(connectionString);
                await context.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
            }));

        return services;
    }
}
