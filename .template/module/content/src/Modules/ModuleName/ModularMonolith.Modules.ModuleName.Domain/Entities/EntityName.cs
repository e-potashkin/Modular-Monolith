// SAMPLE: delete this file when you build your own module.
using ModularMonolith.Modules.ModuleName.Domain.Errors;
using ModularMonolith.Modules.ModuleName.Domain.Events;
using ModularMonolith.Modules.ModuleName.Domain.ValueObjects;

namespace ModularMonolith.Modules.ModuleName.Domain.Entities;

/// <summary>
/// The example aggregate root. It is built only through <see cref="Place"/> and changes only
/// through <see cref="Close"/>. The aggregate raises its domain events; a handler never does.
/// </summary>
public sealed class EntityName : AggregateRoot
{
    private EntityName(EntityNameName name, DateTimeOffset placedOn)
    {
        Name = name;
        PlacedOn = placedOn;
    }

    // Required by EF Core when it materialises a stored row.
    private EntityName()
    {
        Name = null!;
    }

    /// <summary>The item's name. Two items may share one.</summary>
    public EntityNameName Name { get; private set; }

    /// <summary>When the item was placed, in UTC.</summary>
    public DateTimeOffset PlacedOn { get; private set; }

    /// <summary>Whether the item is closed. Closed is final.</summary>
    public bool IsClosed { get; private set; }

    /// <summary>
    /// Creates the aggregate and records that it was placed, or says every reason why it cannot exist.
    /// The command's validator tells a caller the same reasons earlier; this guards every other path.
    /// </summary>
    /// <param name="name">The item's name: see <see cref="EntityNameName.Create"/>.</param>
    /// <param name="placedOn">When the item was placed.</param>
    /// <returns>The new aggregate, carrying an <see cref="EntityNamePlaced"/> event, or the reasons it is refused.</returns>
    public static ErrorOr<EntityName> Place(string name, DateTimeOffset placedOn)
    {
        var checkedName = EntityNameName.Create(name);
        if (checkedName.IsError)
        {
            return checkedName.Errors;
        }

        var aggregate = new EntityName(checkedName.Value, placedOn);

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
