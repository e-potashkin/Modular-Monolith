using Microsoft.EntityFrameworkCore;

namespace ModularMonolith.SharedKernel.Infrastructure.Persistence.Admin;

/// <summary>
/// The admin database: the tenant registry and nothing else. It is migrated once, before any
/// tenant database, because the runner cannot enumerate tenants until this table exists.
/// </summary>
/// <param name="options">The options for this context.</param>
public sealed class AdminDbContext(DbContextOptions<AdminDbContext> options) : DbContext(options)
{
    /// <summary>The schema holding the registry.</summary>
    public const string Schema = "admin";

    /// <summary>The tenants this service serves.</summary>
    public DbSet<TenantRecord> Tenants => Set<TenantRecord>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<TenantRecord>(entity =>
        {
            entity.ToTable("tenants");
            entity.HasKey(tenant => tenant.Id);
            entity.HasIndex(tenant => tenant.IsEnabled);

            // Two tenants pointing at one database would silently share data, which is the single
            // failure this whole isolation model exists to prevent. The database refuses it.
            entity.HasIndex(tenant => tenant.ConnectionString).IsUnique();
        });

        base.OnModelCreating(modelBuilder);
    }
}
