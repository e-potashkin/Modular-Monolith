using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularMonolith.Modules.Catalog.Domain.Entities;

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
        builder.Property(product => product.Name).IsRequired().HasMaxLength(Product.NameMaxLength);

        // No precision and no scale: the module states no largest price and no decimal places.
        builder.Property(product => product.Price).IsRequired();
        builder.Property(product => product.Status).IsRequired();

        // The list reads one page in this order. That a name belongs to one product is held by a unique
        // index over the lower-cased name, which the UniqueProductName migration creates.
        builder.HasIndex(product => new { product.Name, product.Id });
    }
}
