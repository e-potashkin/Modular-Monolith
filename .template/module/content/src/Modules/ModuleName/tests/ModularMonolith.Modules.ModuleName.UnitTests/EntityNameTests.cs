// SAMPLE: delete this file when you build your own module.
using ModularMonolith.Modules.ModuleName.Domain.Entities;
using ModularMonolith.Modules.ModuleName.Domain.Errors;
using ModularMonolith.Modules.ModuleName.Domain.Events;

namespace ModularMonolith.Modules.ModuleName.UnitTests;

public sealed class EntityNameTests
{
    private static readonly DateTimeOffset PlacedOn = new(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);

    [Test]
    public async Task Placing_raises_the_placed_event()
    {
        var aggregate = EntityName.Place("item-1", PlacedOn);

        var raised = aggregate.DomainEvents.OfType<EntityNamePlaced>().Single();
        await Assert.That(raised.EntityNameId).IsEqualTo(aggregate.Id);
        await Assert.That(raised.OccurredOn).IsEqualTo(PlacedOn);
        await Assert.That(aggregate.IsClosed).IsFalse();
    }

    [Test]
    public async Task Closing_moves_the_item_and_raises_the_closed_event()
    {
        var aggregate = EntityName.Place("item-1", PlacedOn);
        var closedOn = PlacedOn.AddDays(1);

        var result = aggregate.Close(closedOn);

        await Assert.That(result.IsError).IsFalse();
        await Assert.That(aggregate.IsClosed).IsTrue();
        var raised = aggregate.DomainEvents.OfType<EntityNameClosed>().Single();
        await Assert.That(raised.EntityNameId).IsEqualTo(aggregate.Id);
        await Assert.That(raised.OccurredOn).IsEqualTo(closedOn);
    }

    [Test]
    public async Task Closing_a_closed_item_returns_the_reason_and_raises_nothing()
    {
        var aggregate = EntityName.Place("item-1", PlacedOn);
        aggregate.Close(PlacedOn);
        aggregate.ClearDomainEvents();

        var result = aggregate.Close(PlacedOn.AddDays(1));

        await Assert.That(result.FirstError).IsEqualTo(EntityNameErrors.AlreadyClosed);
        await Assert.That(aggregate.DomainEvents).IsEmpty();
    }
}
