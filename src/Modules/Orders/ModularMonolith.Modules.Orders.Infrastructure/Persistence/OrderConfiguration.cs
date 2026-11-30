using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Order;

namespace ModularMonolith.Modules.Orders.Infrastructure;

/// <summary>Maps the order aggregate into the module's own schema.</summary>
public sealed class OrderConfiguration : IEntityTypeConfiguration<Aggregate>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Aggregate> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // The designed table name: the entity name lower-cased, plus "s" unless it already ends in one.
        builder.ToTable("orders");
        builder.HasKey(aggregate => aggregate.Id);
        builder.Property(aggregate => aggregate.Id).ValueGeneratedNever();
        builder.Property(aggregate => aggregate.Reference).IsRequired().HasMaxLength(Aggregate.ReferenceMaxLength);
        builder.Property(aggregate => aggregate.PlacedOn).IsRequired();
        builder.Property(aggregate => aggregate.Status).IsRequired();
        builder.Property(aggregate => aggregate.FollowUpPending).IsRequired();

        // The caller reference is a natural unique business key; the database is the backstop.
        builder.HasIndex(aggregate => aggregate.Reference).IsUnique();

        // PostgreSQL's system column xmin is the optimistic concurrency token. The Npgsql provider
        // removed UseXminAsConcurrencyToken(); a shadow uint property named xmin is its replacement.
        // The provider treats xmin as a system column, so no migration creates it.
        builder.Property<uint>("xmin").IsRowVersion();

        builder.Ignore(aggregate => aggregate.DomainEvents);

        // The lines belong to the next migration; its OwnsMany mapping replaces this Ignore.
        builder.Ignore(aggregate => aggregate.Lines);
    }
}
