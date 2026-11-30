// SAMPLE: delete this file when you build your own module.
using ModularMonolith.Modules.ModuleName.Domain.Events;
using ModularMonolith.SharedKernel.Domain.Abstractions;

namespace ModularMonolith.Modules.ModuleName.Domain.Entities;

/// <summary>
/// The example aggregate root. It shows four conventions: an identifier generated in the
/// application, a string bounded by a stated limit, a timestamp that carries an offset, and a
/// domain event raised by the aggregate rather than by the handler.
/// </summary>
public class EntityName : AggregateRoot
{
    /// <summary>The longest reference the module accepts.</summary>
    public const int ReferenceMaxLength = 64;

    private EntityName(string reference, DateTimeOffset placedOn)
    {
        Reference = reference;
        PlacedOn = placedOn;
    }

    // Required by EF Core when it materialises a stored row.
    private EntityName()
    {
        Reference = string.Empty;
    }

    /// <summary>The caller's reference for this item.</summary>
    public string Reference { get; private set; }

    /// <summary>When the item was placed. The value keeps its offset.</summary>
    public DateTimeOffset PlacedOn { get; private set; }

    /// <summary>Creates the aggregate and records that it was placed.</summary>
    /// <remarks>
    /// <b>This example is deliberately not idempotent.</b> Two identical requests create two rows:
    /// <c>Reference</c> reads like a natural business key but carries no unique index, and nothing
    /// checks before inserting. The sample is kept at its smallest, so it shows the layers rather
    /// than every rule.
    /// <para>
    /// A real retryable command must not copy that. <c>.claude/rules/system-design.md</c> requires
    /// a natural unique business key or a check before executing, and
    /// <c>.claude/rules/testing.md</c> requires a test that runs the command twice and asserts one
    /// row. Add the unique index in a migration and return a conflict error on the second call.
    /// </para>
    /// </remarks>
    /// <param name="reference">The caller's reference.</param>
    /// <param name="placedOn">When the item was placed.</param>
    /// <returns>The new aggregate, carrying an <see cref="EntityNamePlaced"/> event.</returns>
    public static EntityName Place(string reference, DateTimeOffset placedOn)
    {
        var aggregate = new EntityName(reference, placedOn);

        // The event is raised here because that is where the rule lives. Nothing dispatches
        // it yet: the shared kernel has the abstractions and no dispatcher, so the event
        // accumulates on the tracked aggregate. Publishing it is a later roadmap step.
        aggregate.Raise(new EntityNamePlaced(aggregate.Id, placedOn));
        return aggregate;
    }
}
