// SAMPLE: delete this file when you build your own module.
using ModularMonolith.Modules.ModuleName.Domain.Errors;
using ModularMonolith.Modules.ModuleName.Domain.Events;

namespace ModularMonolith.Modules.ModuleName.Domain.Entities;

/// <summary>
/// The example aggregate root. It is built only through <see cref="Place"/> and changes only
/// through <see cref="Close"/>. The aggregate raises its domain events; a handler never does.
/// </summary>
public sealed class EntityName : AggregateRoot
{
    /// <summary>The longest name the module accepts.</summary>
    public const int NameMaxLength = 64;

    private EntityName(string name, DateTimeOffset placedOn)
    {
        Name = name;
        PlacedOn = placedOn;
    }

    // Required by EF Core when it materialises a stored row.
    private EntityName()
    {
        Name = string.Empty;
    }

    /// <summary>The item's name. Two items may share one.</summary>
    public string Name { get; private set; }

    /// <summary>When the item was placed, in UTC.</summary>
    public DateTimeOffset PlacedOn { get; private set; }

    /// <summary>Whether the item is closed. Closed is final.</summary>
    public bool IsClosed { get; private set; }

    /// <summary>
    /// Creates the aggregate and records that it was placed, or says every reason why it cannot exist.
    /// The command's validator tells a caller the same reasons earlier; this guards every other path.
    /// </summary>
    /// <param name="name">The item's name: 1 to <see cref="NameMaxLength"/> characters, not blank.</param>
    /// <param name="placedOn">When the item was placed.</param>
    /// <returns>The new aggregate, carrying an <see cref="EntityNamePlaced"/> event, or the reasons it is refused.</returns>
    public static ErrorOr<EntityName> Place(string name, DateTimeOffset placedOn)
    {
        List<Error> errors = [];
        if (string.IsNullOrWhiteSpace(name) || name.Length > NameMaxLength)
        {
            errors.Add(EntityNameErrors.NameOutOfRange);
        }

        if (name is not null && name.Contains('\0', StringComparison.Ordinal))
        {
            errors.Add(EntityNameErrors.NameHoldsNul);
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        var aggregate = new EntityName(name!, placedOn);

        // The unit of work dispatches this after it commits; see DomainEventDispatchInterceptor.
        aggregate.Raise(new EntityNamePlaced(aggregate.Id, placedOn));
        return aggregate;
    }

    /// <summary>
    /// Closes the item and records it. A refused move changes nothing and raises nothing. No
    /// sample command calls this: a handler that does returns the reason when the move is refused.
    /// </summary>
    /// <param name="occurredOn">When the item was closed.</param>
    /// <returns>Success, or the reason the move is refused.</returns>
    public ErrorOr<Success> Close(DateTimeOffset occurredOn)
    {
        if (IsClosed)
        {
            return EntityNameErrors.AlreadyClosed;
        }

        IsClosed = true;
        Raise(new EntityNameClosed(Id, occurredOn));
        return Result.Success;
    }
}
