using System.Globalization;
using ModularMonolith.Modules.Catalog.Application.Persistence;

namespace ModularMonolith.Modules.Catalog.Infrastructure.Persistence;

/// <summary>The Catalog module's context. It owns one schema and maps nothing outside it.</summary>
/// <param name="options">The options for this context.</param>
public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options), ICatalogUnitOfWork
{
    /// <summary>The module's schema: its name, lower-cased, as the module base class spells it.</summary>
    public static readonly string SchemaName = "Catalog".ToLower(CultureInfo.InvariantCulture);

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.HasDefaultSchema(SchemaName);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CatalogDbContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }
}
