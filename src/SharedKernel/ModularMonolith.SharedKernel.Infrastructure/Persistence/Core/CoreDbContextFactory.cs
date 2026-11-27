using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ModularMonolith.SharedKernel.Infrastructure.Persistence.Core;

/// <summary>Lets the EF Core command-line tools build the core context without running the host.</summary>
public sealed class CoreDbContextFactory : IDesignTimeDbContextFactory<CoreDbContext>
{
    /// <inheritdoc />
    public CoreDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<CoreDbContext>();
        TenantDbContextFactory<CoreDbContext>.ConfigureOptions(
            builder,
            DesignTimeConnection.Placeholder,
            Schemas.Core);

        return new CoreDbContext(builder.Options);
    }
}
