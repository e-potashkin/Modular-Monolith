using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularMonolith.Modules.Catalog.Domain.Entities;
using ModularMonolith.Modules.Catalog.Domain.ValueObjects;

namespace ModularMonolith.Modules.Catalog.Infrastructure.Persistence;

/// <summary>Maps the product aggregate into the module's own schema.</summary>
public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("products");
        builder.HasKey(product => product.Id);
        builder.Property(product => product.Id).ValueGeneratedNever();

        // Each value object is one value in one column, so a conversion is enough.
        builder.Property(product => product.Name)
            .IsRequired()
            .HasMaxLength(ProductName.MaxLength)
            .HasConversion(name => name.Value, stored => NameFromStored(stored));

        // No precision and no scale: the module states no largest price and no decimal places.
        builder.Property(product => product.Price)
            .IsRequired()
            .HasConversion(price => price.Value, stored => PriceFromStored(stored));
        builder.Property(product => product.Status).IsRequired();

        // The list reads one page in this order. That a name belongs to one product is held by a unique
        // index over the lower-cased name, which the UniqueProductName migration creates.
        builder.HasIndex(product => new { product.Name, product.Id });
    }

    // ErrorOr hands back null as the value of an error, so a wrong stored value is refused here. It can
    // only come from outside the application, and nothing a caller sends leads to it.
    private static ProductName NameFromStored(string stored) => ProductName.Create(stored).Match(
        name => name,
        _ => throw new InvalidOperationException("A stored product holds a name the module does not accept."));

    private static Price PriceFromStored(decimal stored) => Price.Create(stored).Match(
        price => price,
        _ => throw new InvalidOperationException("A stored product holds a negative price."));
}
