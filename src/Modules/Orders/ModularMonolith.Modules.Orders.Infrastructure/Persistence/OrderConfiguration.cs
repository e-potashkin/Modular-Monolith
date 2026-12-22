using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularMonolith.Modules.Orders.Domain.Entities;

namespace ModularMonolith.Modules.Orders.Infrastructure.Persistence;

/// <summary>Maps the order aggregate into the module's own schema.</summary>
public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // The designed table name: the entity name lower-cased, plus "s" unless it already ends in one.
        builder.ToTable("orders");
        builder.HasKey(aggregate => aggregate.Id);
        builder.Property(aggregate => aggregate.Id).ValueGeneratedNever();
        builder.Property(aggregate => aggregate.PlacedOn).IsRequired();
        builder.Property(aggregate => aggregate.Status).IsRequired();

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
