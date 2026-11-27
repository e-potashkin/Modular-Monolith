using Microsoft.EntityFrameworkCore;

namespace ModularMonolith.SharedKernel.Infrastructure.Persistence.Core;

/// <summary>
/// The platform tables that live inside every tenant database but belong to no single module:
/// the outbox, and later the inbox and scheduled jobs. It is migrated first within a tenant,
/// before any module.
/// </summary>
/// <param name="options">The options for this context.</param>
public sealed class CoreDbContext(DbContextOptions<CoreDbContext> options) : DbContext(options)
{
    /// <summary>Integration events waiting to be published.</summary>
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.HasDefaultSchema(Schemas.Core);
        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.ToTable("outbox_messages");
            entity.HasKey(message => message.Id);
            entity.Property(message => message.Type).HasMaxLength(512);
            entity.HasIndex(message => message.ProcessedOn);
        });

        base.OnModelCreating(modelBuilder);
    }
}
