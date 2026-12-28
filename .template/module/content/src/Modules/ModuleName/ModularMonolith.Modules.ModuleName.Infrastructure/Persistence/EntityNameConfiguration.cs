// SAMPLE: delete this file when you build your own module.
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularMonolith.Modules.ModuleName.Domain.Entities;
using ModularMonolith.Modules.ModuleName.Domain.ValueObjects;

namespace ModularMonolith.Modules.ModuleName.Infrastructure.Persistence;

/// <summary>Maps the example aggregate into the module's own schema.</summary>
public sealed class EntityNameConfiguration : IEntityTypeConfiguration<EntityName>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<EntityName> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // The designed table name: the entity name lower-cased, plus "s" unless it already ends in one.
        builder.ToTable("EntityTableName");
        builder.HasKey(aggregate => aggregate.Id);
        builder.Property(aggregate => aggregate.Id).ValueGeneratedNever();

        // One value in one column, so a conversion is enough.
        builder.Property(aggregate => aggregate.Name)
            .IsRequired()
            .HasMaxLength(EntityNameName.MaxLength)
            .HasConversion(name => name.Value, stored => FromStored(stored));
        builder.Property(aggregate => aggregate.PlacedOn).IsRequired();
        builder.Property(aggregate => aggregate.IsClosed).IsRequired();
    }

    // ErrorOr hands back null as the value of an error, so a wrong stored value is refused here. It can
    // only come from outside the application, and nothing a caller sends leads to it.
    private static EntityNameName FromStored(string stored) => EntityNameName.Create(stored).Match(
        name => name,
        _ => throw new InvalidOperationException("A stored item holds a name the module does not accept."));
}
