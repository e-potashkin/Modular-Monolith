using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace ModularMonolith.Modules.ModuleName.Infrastructure;

/// <summary>The ModuleName module's context. It owns one schema and maps nothing outside it.</summary>
/// <param name="options">The options for this context.</param>
public sealed class ModuleNameDbContext(DbContextOptions<ModuleNameDbContext> options) : DbContext(options)
{
    /// <summary>The module's schema: its name, lower-cased, as the module base class spells it.</summary>
    public static readonly string SchemaName = "ModuleName".ToLower(CultureInfo.InvariantCulture);

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.HasDefaultSchema(SchemaName);

        base.OnModelCreating(modelBuilder);
    }
}
