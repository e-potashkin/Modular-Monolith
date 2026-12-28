using ErrorOr;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using MockQueryable;
using ModularMonolith.Modules.Catalog.Contracts;
using ModularMonolith.Modules.Orders.Application;
using ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder;
using ModularMonolith.Modules.Orders.Application.Common;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;
using ModularMonolith.Modules.Orders.Domain.ValueObjects;
using ModularMonolith.SharedKernel.Application;
using ModularMonolith.SharedKernel.Application.Persistence;

namespace ModularMonolith.Modules.Orders.UnitTests;

public sealed class PlaceOrderTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);

    private static readonly PlaceOrderLine[] OneLine = [new(Guid.CreateVersion7(), 1)];

    [Test]
    public async Task Valid_command_returns_the_new_identifier_and_stores_a_v7_aggregate(CancellationToken cancellationToken)
    {
        var (sender, repository, unitOfWork, catalog) = Build();

        ErrorOr<Guid> result = await sender.Send(new PlaceOrderCommand(OneLine), cancellationToken);

        await Assert.That(result.IsError).IsFalse();
        var stored = repository.Added.Single();
        await Assert.That(result.Value).IsEqualTo(stored.Id);
        await Assert.That(stored.Id.Version).IsEqualTo(7);
        await Assert.That(stored.Lines).IsEquivalentTo([OrderLine.Create(OneLine[0].ProductId, Quantity.Create(1).Value, FakeProductAvailabilityService.Price).Value]);
        await Assert.That(stored.PlacedOn).IsEqualTo(Now);
        await Assert.That(unitOfWork.Saves).IsEqualTo(1);
    }

    [Test]
    public async Task An_invalid_command_returns_a_validation_error_and_stores_nothing(CancellationToken cancellationToken)
    {
        var (sender, repository, unitOfWork, catalog) = Build();

        ErrorOr<Guid> result = await sender.Send(new PlaceOrderCommand([]), cancellationToken);

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError.Type).IsEqualTo(ErrorType.Validation);
        await Assert.That(repository.Added.Count).IsEqualTo(0);
        await Assert.That(unitOfWork.Saves).IsEqualTo(0);
        await Assert.That(catalog.Questions).IsEmpty();
    }

    /// <summary>The Catalog is asked once about all the products, and each line keeps its price.</summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task The_catalog_is_asked_once_and_each_line_stores_the_price_it_answered(CancellationToken cancellationToken)
    {
        var (sender, repository, _, catalog) = Build();
        PlaceOrderLine[] lines = [new(Guid.CreateVersion7(), 2), new(Guid.CreateVersion7(), 5)];
        catalog.Answer(new ProductAvailability.Available(lines[0].ProductId, 19.99m));
        catalog.Answer(new ProductAvailability.Available(lines[1].ProductId, 5m));

        await sender.Send(new PlaceOrderCommand(lines), cancellationToken);

        await Assert.That(catalog.Questions.Single()).IsEquivalentTo(lines.Select(line => line.ProductId));
        await Assert.That(repository.Added.Single().Lines).IsEquivalentTo(
        [
            OrderLine.Create(lines[0].ProductId, Quantity.Create(2).Value, 19.99m).Value,
            OrderLine.Create(lines[1].ProductId, Quantity.Create(5).Value, 5m).Value,
        ]);
    }

    /// <summary>A price that no line can hold is the Catalog's fault, so the request fails and nothing is stored.</summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_negative_price_from_the_catalog_fails_the_request_and_stores_nothing(CancellationToken cancellationToken)
    {
        var (sender, repository, unitOfWork, catalog) = Build();
        catalog.Answer(new ProductAvailability.Available(OneLine[0].ProductId, -1m));

        ErrorOr<Guid> result = await sender.Send(new PlaceOrderCommand(OneLine), cancellationToken);

        await Assert.That(result.Errors).IsEquivalentTo([OrderErrors.LinePriceNegative]);
        await Assert.That(repository.Added).IsEmpty();
        await Assert.That(unitOfWork.Saves).IsEqualTo(0);
    }

    [Test]
    public async Task An_order_with_refused_products_names_each_with_its_reason_and_stores_nothing(CancellationToken cancellationToken)
    {
        var (sender, repository, unitOfWork, catalog) = Build();
        var (held, unknown, discontinued) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        catalog.Answer(new ProductAvailability.NotHeld(unknown));
        catalog.Answer(new ProductAvailability.Discontinued(discontinued));

        var result = await sender.Send(
            new PlaceOrderCommand([new(held, 1), new(unknown, 1), new(discontinued, 1)]),
            cancellationToken);

        await Assert.That(result.FirstError.Code).IsEqualTo(OrderErrors.ProductsCannotBeOrdered.Code);
        await Assert.That((IReadOnlyCollection<RefusedProduct>)result.FirstError.Metadata!["products"]).IsEquivalentTo(
        [
            new RefusedProduct(unknown, RefusalReason.NotHeld),
            new RefusedProduct(discontinued, RefusalReason.Discontinued),
        ]);
        await Assert.That(repository.Added).IsEmpty();
        await Assert.That(unitOfWork.Saves).IsEqualTo(0);
    }

    /// <summary>
    /// The validator guards the mediator's path only. The value object guards every other one.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_quantity_out_of_range_is_refused_even_when_no_validator_ran(CancellationToken cancellationToken)
    {
        var (repository, unitOfWork) = (new FakeRepository(), new FakeUnitOfWork());
        var handler = new PlaceOrderCommandHandler(
            new FakeProductAvailabilityService(), repository, unitOfWork, new FixedTimeProvider(Now));

        var result = await handler.Handle(new PlaceOrderCommand([new(Guid.CreateVersion7(), -5)]), cancellationToken);

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError).IsEqualTo(OrderErrors.QuantityOutOfRange);
        await Assert.That(repository.Added).IsEmpty();
        await Assert.That(unitOfWork.Saves).IsEqualTo(0);
    }

    /// <summary>The order guards itself when no validator ran, and reports the reasons it is refused.</summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_wrong_order_is_refused_even_when_no_validator_ran(CancellationToken cancellationToken)
    {
        var (repository, unitOfWork) = (new FakeRepository(), new FakeUnitOfWork());
        var handler = new PlaceOrderCommandHandler(
            new FakeProductAvailabilityService(), repository, unitOfWork, new FixedTimeProvider(Now));
        var repeated = Guid.CreateVersion7();

        var empty = await handler.Handle(new PlaceOrderCommand([]), cancellationToken);
        var twice = await handler.Handle(new PlaceOrderCommand([new(repeated, 1), new(repeated, 2)]), cancellationToken);

        await Assert.That(empty.ErrorsOrEmptyList).IsEquivalentTo([OrderErrors.NoLines]);
        await Assert.That(twice.ErrorsOrEmptyList).IsEquivalentTo([OrderErrors.ProductRepeated(repeated)]);
        await Assert.That(repository.Added).IsEmpty();
        await Assert.That(unitOfWork.Saves).IsEqualTo(0);
    }

    private static (ISender Sender, FakeRepository Repository, FakeUnitOfWork UnitOfWork, FakeProductAvailabilityService Catalog) Build()
    {
        var repository = new FakeRepository();
        var unitOfWork = new FakeUnitOfWork();
        var catalog = new FakeProductAvailabilityService();
        var provider = new ServiceCollection()
            .AddLogging()

            // The host registers the mediator, its behaviours and the validators for every module
            // assembly it discovers; the module registers only what it owns. Compose both here, so
            // the pipeline under test is the one that runs in the host.
            .AddSharedApplication(typeof(PlaceOrderCommand).Assembly)
            .AddApplication()
            .AddSingleton<IRepository<Order>>(repository)
            .AddSingleton<IUnitOfWork>(unitOfWork)
            .AddSingleton<IProductAvailabilityService>(catalog)
            .AddSingleton<TimeProvider>(new FixedTimeProvider(Now))
            .BuildServiceProvider();

        return (provider.GetRequiredService<ISender>(), repository, unitOfWork, catalog);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakeRepository : IRepository<Order>
    {
        public List<Order> Added { get; } = [];

        public Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Added.FirstOrDefault(a => a.Id == id));

        // The handler reads through EF's async operators, which refuse a plain in-memory query.
        // BuildMock() returns one backed by an async query provider.
        public IQueryable<Order> GetQueryable() => Added.BuildMock();

        public IQueryable<Order> GetTrackingQueryable() => Added.BuildMock();

        public void Add(Order aggregate) => Added.Add(aggregate);

        public void Remove(Order aggregate) => Added.Remove(aggregate);
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int Saves { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            Saves++;
            return Task.FromResult(1);
        }
    }
}
