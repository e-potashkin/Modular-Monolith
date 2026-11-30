using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;

namespace ModularMonolith.Modules.ModuleName.Infrastructure.Persistence;

/// <summary>Lets the EF Core command-line tools build the module's context without running the host.</summary>
public sealed class ModuleNameDbContextFactory : IDesignTimeDbContextFactory<ModuleNameDbContext>
{
    /// <inheritdoc />
    public ModuleNameDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<ModuleNameDbContext>();
        ModuleDataAccess.ConfigureOptions(
            builder,
            DesignTimeConnection.Placeholder,
            ModuleNameDbContext.SchemaName);

        return new ModuleNameDbContext(builder.Options);
    }
}
