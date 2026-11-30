using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ModularMonolith.SharedKernel.Application.Messaging;

namespace ModularMonolith.SharedKernel.Infrastructure.Persistence;

/// <summary>Registers a module's <see cref="DbContext"/> against the service's one database.</summary>
public static class ModuleDataAccess
{
    /// <summary>The configuration key holding the database connection string.</summary>
    public const string ConnectionName = "Postgres";

    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers <typeparamref name="TContext"/> as a scoped context on the single configured
        /// connection, with its migrations-history table in the module's own schema under EF Core's
        /// default name. Two contexts in one database, each with its history table in its own schema,
        /// track their migrations independently (ADR-0004).
        /// </summary>
        /// <typeparam name="TContext">The module's context.</typeparam>
        /// <param name="schema">The module's schema, which also holds its history table.</param>
        /// <returns>The same service collection, for chaining.</returns>
        public IServiceCollection AddModuleDataAccess<TContext>(string schema)
            where TContext : DbContext
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentException.ThrowIfNullOrWhiteSpace(schema);

            services.TryAddScoped<DomainEventDispatchResult>();

            // The same scoped instance under its read interface, so a module's application layer
            // learns the dispatch outcome without referencing this project.
            services.TryAddScoped<IDomainEventDispatchResult>(provider =>
                provider.GetRequiredService<DomainEventDispatchResult>());

            services.TryAddScoped<DomainEventDispatchInterceptor>();

            // AddDbContext registers the context scoped by default; that is deliberate.
            services.AddDbContext<TContext>((provider, options) =>
            {
                var connectionString = provider.GetRequiredService<IConfiguration>()
                    .GetConnectionString(ConnectionName)
                    ?? throw new InvalidOperationException(
                        $"No '{ConnectionName}' connection string is configured.");

                ConfigureOptions(options, connectionString, schema);
                options.AddInterceptors(provider.GetRequiredService<DomainEventDispatchInterceptor>());
            });

            return services;
        }
    }

    /// <summary>
    /// Points a context at the database and puts its migrations-history table in the owning schema.
    /// Shared with the design-time factories so the tools see the same configuration.
    /// </summary>
    /// <param name="builder">The options builder to configure.</param>
    /// <param name="connectionString">The connection string.</param>
    /// <param name="schema">The owning schema.</param>
    public static void ConfigureOptions(DbContextOptionsBuilder builder, string connectionString, string schema)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseNpgsql(connectionString, npgsql =>
            npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, schema));
    }
}
