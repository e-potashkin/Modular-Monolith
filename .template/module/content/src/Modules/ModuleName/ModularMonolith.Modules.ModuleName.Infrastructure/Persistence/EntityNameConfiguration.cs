// SAMPLE: delete this file when you build your own module.
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularMonolith.Modules.ModuleName.Domain.Entities;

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
        builder.Property(aggregate => aggregate.Name).IsRequired().HasMaxLength(EntityName.NameMaxLength);
        builder.Property(aggregate => aggregate.PlacedOn).IsRequired();
        builder.Property(aggregate => aggregate.IsClosed).IsRequired();
    }
}
