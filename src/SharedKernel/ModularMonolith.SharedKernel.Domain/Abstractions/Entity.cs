namespace ModularMonolith.SharedKernel.Domain.Abstractions;

/// <summary>
/// An object with an identity that persists across changes to its values.
/// Identifiers are GUID version 7 and are generated here, never by the database.
/// </summary>
public abstract class Entity
{
    /// <summary>Creates an entity with a freshly generated identifier.</summary>
    protected Entity()
        : this(Guid.CreateVersion7())
    {
    }

    /// <summary>Creates an entity with a known identifier.</summary>
    /// <param name="id">The identifier to adopt.</param>
    protected Entity(Guid id) => Id = id;

    /// <summary>The entity's identity.</summary>
    public Guid Id { get; private init; }

    /// <inheritdoc />
    public override bool Equals(object? obj) =>
        obj is Entity other && other.GetType() == GetType() && other.Id == Id;

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(GetType(), Id);
}
