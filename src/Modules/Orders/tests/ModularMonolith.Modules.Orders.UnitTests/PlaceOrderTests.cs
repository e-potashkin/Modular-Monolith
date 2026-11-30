using ErrorOr;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MockQueryable;
using ModularMonolith.Modules.Orders.Application;
using ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.SharedKernel.Application;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Application.Persistence;
using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Entities.Order;

namespace ModularMonolith.Modules.Orders.UnitTests;

public sealed class PlaceOrderTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);

    private static readonly OrderLine[] OneLine = [new OrderLine(Guid.CreateVersion7(), 1)];

    [Test]
    public async Task Valid_command_returns_the_new_identifier_and_stores_a_v7_aggregate(CancellationToken cancellationToken)
    {
        var (sender, repository, unitOfWork) = Build();

        ErrorOr<Guid> result = await sender.Send(new PlaceOrderCommand("REF-000123", OneLine), cancellationToken);

        await Assert.That(result.IsError).IsFalse();
        var stored = repository.Added.Single();
        await Assert.That(result.Value).IsEqualTo(stored.Id);
        await Assert.That(stored.Id.Version).IsEqualTo(7);
        await Assert.That(stored.Reference).IsEqualTo("REF-000123");
        await Assert.That(stored.Lines).IsEquivalentTo(OneLine);
        await Assert.That(stored.PlacedOn).IsEqualTo(Now);
        await Assert.That(unitOfWork.Saves).IsEqualTo(1);
    }

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    public async Task Blank_reference_returns_a_validation_error_instead_of_throwing(string reference, CancellationToken cancellationToken)
    {
        var (sender, repository, unitOfWork) = Build();

        ErrorOr<Guid> result = await sender.Send(new PlaceOrderCommand(reference, OneLine), cancellationToken);

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError.Type).IsEqualTo(ErrorType.Validation);
        await Assert.That(repository.Added.Count).IsEqualTo(0);
        await Assert.That(unitOfWork.Saves).IsEqualTo(0);
    }

    [Test]
    public async Task Over_long_reference_returns_a_validation_error_instead_of_throwing(CancellationToken cancellationToken)
    {
        var (sender, _, _) = Build();

        ErrorOr<Guid> result = await sender.Send(new PlaceOrderCommand(new string('x', 65), OneLine), cancellationToken);

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError.Type).IsEqualTo(ErrorType.Validation);
    }

    private static (ISender Sender, FakeRepository Repository, FakeUnitOfWork UnitOfWork) Build()
    {
        var repository = new FakeRepository();
        var unitOfWork = new FakeUnitOfWork();
        var provider = new ServiceCollection()
            .AddLogging()

            // The host registers the mediator, its behaviours and the validators for every module
            // assembly it discovers; the module registers only what it owns. Compose both here, so
            // the pipeline under test is the one that runs in the host.
            .AddSharedApplication(typeof(PlaceOrderCommand).Assembly)
            .AddApplication()
            .AddSingleton<IRepository<Aggregate>>(repository)
            .AddSingleton<IUnitOfWork>(unitOfWork)

            // The host registers the dispatcher's outcome scoped; no dispatcher runs here, so it stays empty.
            .AddScoped<IDomainEventDispatchResult, NoDispatchFailures>()
            .AddSingleton<TimeProvider>(new FixedTimeProvider(Now))
            .BuildServiceProvider();

        return (provider.GetRequiredService<ISender>(), repository, unitOfWork);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakeRepository : IRepository<Aggregate>
    {
        public List<Aggregate> Added { get; } = [];

        public Task<Aggregate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Added.FirstOrDefault(a => a.Id == id));

        // The handler reads through EF's async operators, which refuse a plain in-memory query.
        // BuildMock() returns one backed by an async query provider.
        public IQueryable<Aggregate> GetQueryable() => Added.BuildMock();

        public IQueryable<Aggregate> GetTrackingQueryable() => Added.BuildMock();

        public void Add(Aggregate aggregate) => Added.Add(aggregate);

        public void Remove(Aggregate aggregate) => Added.Remove(aggregate);
    }

    /// <summary>A dispatch outcome with nothing to report: these tests never fail a handler.</summary>
    private sealed class NoDispatchFailures : IDomainEventDispatchResult
    {
        public int Succeeded => 0;

        public IReadOnlyList<DomainEventHandlerFailure> Failures => [];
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
