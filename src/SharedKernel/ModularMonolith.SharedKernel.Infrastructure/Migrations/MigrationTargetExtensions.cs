using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ModularMonolith.SharedKernel.Infrastructure.Migrations;

/// <summary>Registers migration targets.</summary>
public static class MigrationTargetExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers a context so the migration runner applies it to the service's database. The
        /// context must also be registered, normally with <c>AddModuleDataAccess</c>.
        /// </summary>
        /// <typeparam name="TContext">The context to migrate.</typeparam>
        /// <param name="name">The target's name, normally the module's name.</param>
        /// <param name="order">Ascending. Targets that share an order are applied by name.</param>
        /// <returns>The same service collection, for chaining.</returns>
        public IServiceCollection AddMigrationTarget<TContext>(string name, int order)
            where TContext : DbContext
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentException.ThrowIfNullOrWhiteSpace(name);

            services.AddSingleton(new MigrationTarget(
                name,
                order,
                static async (provider, cancellationToken) =>
                {
                    await using var scope = provider.CreateAsyncScope();
                    var context = scope.ServiceProvider.GetRequiredService<TContext>();
                    await context.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
                }));

            return services;
        }
    }
}
