using Microsoft.EntityFrameworkCore;

namespace ModularMonolith.SharedKernel.Infrastructure.Persistence;

/// <summary>
/// Builds a context against one tenant's database. Needed because the connection string is not
/// known at registration time: it is resolved per request, and per iteration of the migration loop.
/// </summary>
/// <typeparam name="TContext">The context built.</typeparam>
public interface ITenantDbContextFactory<out TContext>
    where TContext : DbContext
{
    /// <summary>Builds a context bound to the given database.</summary>
    /// <param name="connectionString">The tenant's connection string.</param>
    /// <returns>A new context. The caller disposes it.</returns>
    TContext Create(string connectionString);
}
