namespace ModularMonolith.SharedKernel.Infrastructure.Persistence.Core;

/// <summary>
/// The platform tables that live in the `core` schema but belong to no single module. It
/// holds none today, and it is still migrated first, before any module.
/// </summary>
/// <param name="options">The options for this context.</param>
public sealed class CoreDbContext(DbContextOptions<CoreDbContext> options) : DbContext(options)
{
    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.HasDefaultSchema(Schemas.Core);

        base.OnModelCreating(modelBuilder);
    }
}
