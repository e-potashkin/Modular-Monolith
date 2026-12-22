using Microsoft.EntityFrameworkCore.Design;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;

namespace ModularMonolith.Modules.Catalog.Infrastructure.Persistence;

/// <summary>Lets the EF Core command-line tools build the module's context without running the host.</summary>
public sealed class CatalogDbContextFactory : IDesignTimeDbContextFactory<CatalogDbContext>
{
    /// <inheritdoc />
    public CatalogDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<CatalogDbContext>();
        ModuleDataAccess.ConfigureOptions(
            builder,
            DesignTimeConnection.Placeholder,
            CatalogDbContext.SchemaName);

        return new CatalogDbContext(builder.Options);
    }
}
