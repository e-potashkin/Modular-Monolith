using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.ValueObjects;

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

                // Never generated: EF's convention makes a Guid key property value-generated on add,
                // and this identifier belongs to the Catalog.
                lines.Property(line => line.ProductId).IsRequired().ValueGeneratedNever();

                // One value in one column, so a conversion is enough.
                lines.Property(line => line.Quantity)
                    .IsRequired()
                    .HasConversion(quantity => quantity.Value, stored => FromStored(stored));
                lines.Property(line => line.Price).IsRequired();
                lines.HasKey("OrderId", nameof(OrderLine.ProductId));

                // The primary key leads with OrderId, so it cannot serve a search by product.
                lines.HasIndex(line => line.ProductId);
            });
    }

    // ErrorOr hands back null as the value of an error, so a number out of range is refused here. It
    // can only come from outside the application, and nothing a caller sends leads to it.
    private static Quantity FromStored(int stored) => Quantity.Create(stored).Match(
        quantity => quantity,
        _ => throw new InvalidOperationException("A stored order line holds a quantity out of range."));
}
