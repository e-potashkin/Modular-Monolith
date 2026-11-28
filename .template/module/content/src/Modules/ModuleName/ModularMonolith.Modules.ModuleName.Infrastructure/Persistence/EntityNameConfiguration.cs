// SAMPLE: delete this file when you build your own module.
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Aggregate = global::ModularMonolith.Modules.ModuleName.Domain.EntityName;

namespace ModularMonolith.Modules.ModuleName.Infrastructure;

/// <summary>Maps the example aggregate into the module's own schema.</summary>
public sealed class EntityNameConfiguration : IEntityTypeConfiguration<Aggregate>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Aggregate> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // The designed table name: the entity name lower-cased, plus "s" unless it already ends in one.
        builder.ToTable("EntityTableName");
        builder.HasKey(aggregate => aggregate.Id);
        builder.Property(aggregate => aggregate.Id).ValueGeneratedNever();
        builder.Property(aggregate => aggregate.Reference).IsRequired().HasMaxLength(Aggregate.ReferenceMaxLength);
        builder.Property(aggregate => aggregate.PlacedOn).IsRequired();
        builder.Ignore(aggregate => aggregate.DomainEvents);
    }
}
