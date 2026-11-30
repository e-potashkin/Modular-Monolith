using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularMonolith.Modules.Orders.Domain.Entities;
using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Entities.Order;

namespace ModularMonolith.Modules.Orders.Infrastructure.Persistence;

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

        // The lines are an owned collection: no DbSet, no independent load path, and a lifetime bound to the order.
        // The composite key leads with OrderId, so it also serves the foreign key and needs no second index.
        builder.OwnsMany(
            aggregate => aggregate.Lines,
            lines =>
            {
                lines.ToTable("order_lines");
                lines.WithOwner().HasForeignKey("OrderId");
                lines.Property<Guid>("OrderId").IsRequired();

                // Never generated. It is a key property of a Guid type, so EF's convention would
                // make it value-generated on add, and its generator fires whenever the value is
                // the CLR default — silently replacing the all-zero identifier an uninitialised
                // caller sends. AC-11 records the product as given and resolves it against nothing.
                lines.Property(line => line.ProductId).IsRequired().ValueGeneratedNever();
                lines.Property(line => line.Quantity).IsRequired();
                lines.HasKey("OrderId", nameof(OrderLine.ProductId));
            });
    }
}
