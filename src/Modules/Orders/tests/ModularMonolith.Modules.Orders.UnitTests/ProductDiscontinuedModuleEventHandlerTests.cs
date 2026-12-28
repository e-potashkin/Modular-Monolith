using MockQueryable;
using ModularMonolith.Modules.Catalog.Contracts;
using ModularMonolith.Modules.Orders.Application.Common;
using ModularMonolith.Modules.Orders.Application.Events;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.ValueObjects;
using ModularMonolith.SharedKernel.Application.Persistence;

namespace ModularMonolith.Modules.Orders.UnitTests;

public sealed class ProductDiscontinuedModuleEventHandlerTests
{
    private static readonly DateTimeOffset PlacedOn = new(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);

    [Test]
    public async Task Selects_the_placed_orders_with_a_line_for_the_product(CancellationToken cancellationToken)
    {
        var product = Guid.CreateVersion7();
        var open = OrderFor(product);
        var other = OrderFor(Guid.CreateVersion7());
        var confirmed = OrderFor(product);
        confirmed.Confirm([], PlacedOn);
        var unitOfWork = new CountingUnitOfWork();
        var handler = new ProductDiscontinuedModuleEventHandler(
            new StoredOrders([open, other, confirmed]), unitOfWork, TimeProvider.System);

        await handler.HandleAsync(new ProductDiscontinuedModuleEvent(product), cancellationToken);

        await Assert.That(open.Status).IsEqualTo(OrderStatus.Cancelled);
        await Assert.That(other.Status).IsEqualTo(OrderStatus.Placed);
        await Assert.That(confirmed.Status).IsEqualTo(OrderStatus.Confirmed);
        await Assert.That(unitOfWork.Saves).IsEqualTo(1);
    }

    private static Order OrderFor(Guid product) =>
        Order.Place([OrderLine.Create(product, Quantity.Create(1).Value, FakeProductAvailabilityService.Price).Value], [], PlacedOn).Value;

    /// <summary>Serves the tracked query alone: the reaction changes what it loads.</summary>
    private sealed class StoredOrders(ICollection<Order> orders) : IRepository<Order>
    {
        public IQueryable<Order> GetTrackingQueryable() => orders.BuildMock();

        public IQueryable<Order> GetQueryable() => throw new NotSupportedException();

        public Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public void Add(Order aggregate) => throw new NotSupportedException();

        public void Remove(Order aggregate) => throw new NotSupportedException();
    }

    private sealed class CountingUnitOfWork : IUnitOfWork
    {
        public int Saves { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            Saves++;
            return Task.FromResult(1);
        }
    }
}
