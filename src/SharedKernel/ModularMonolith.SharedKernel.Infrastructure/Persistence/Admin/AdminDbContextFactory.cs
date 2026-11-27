using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ModularMonolith.SharedKernel.Infrastructure.Persistence.Admin;

/// <summary>
/// Lets the EF Core command-line tools build this context without running the host. Every context
/// that owns migrations ships one of these; without it the tools fall back to booting the
/// application, which needs real configuration.
/// </summary>
public sealed class AdminDbContextFactory : IDesignTimeDbContextFactory<AdminDbContext>
{
    /// <inheritdoc />
    public AdminDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<AdminDbContext>();
        TenantDbContextFactory<AdminDbContext>.ConfigureOptions(
            builder,
            DesignTimeConnection.Placeholder,
            AdminDbContext.Schema);

        return new AdminDbContext(builder.Options);
    }
}
