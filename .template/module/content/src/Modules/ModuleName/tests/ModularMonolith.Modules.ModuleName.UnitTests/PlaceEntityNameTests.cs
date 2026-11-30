using ErrorOr;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MockQueryable;
using ModularMonolith.Modules.ModuleName.Application;
using ModularMonolith.Modules.ModuleName.Application.Commands.PlaceEntityName;
using ModularMonolith.Modules.ModuleName.Domain.Errors;
using ModularMonolith.SharedKernel.Application;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Application.Persistence;
using Aggregate = global::ModularMonolith.Modules.ModuleName.Domain.Entities.EntityName;
using Placed = global::ModularMonolith.Modules.ModuleName.Domain.Events.EntityNamePlaced;

namespace ModularMonolith.Modules.ModuleName.UnitTests;

public sealed class PlaceEntityNameTests
{
    private static readonly DateTimeOffset PlacedOn = new(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);

    [Test]
    public async Task Valid_command_returns_the_new_identifier_and_stores_a_v7_aggregate(CancellationToken cancellationToken)
    {
        var (sender, repository, unitOfWork) = Build();

        ErrorOr<Guid> result = await sender.Send(new PlaceEntityNameCommand("REF-000123", PlacedOn), cancellationToken);

        await Assert.That(result.IsError).IsFalse();
        var stored = repository.Added.Single();
        await Assert.That(result.Value).IsEqualTo(stored.Id);
        await Assert.That(stored.Id.Version).IsEqualTo(7);
        await Assert.That(stored.Reference).IsEqualTo("REF-000123");
        await Assert.That(stored.PlacedOn).IsEqualTo(PlacedOn);
        await Assert.That(unitOfWork.Saves).IsEqualTo(1);
    }

    [Test]
    public async Task Aggregate_raises_the_placed_event()
    {
        var aggregate = Aggregate.Place("REF-000123", PlacedOn);

        var raised = aggregate.DomainEvents.OfType<Placed>().Single();
        await Assert.That(raised.EntityNameId).IsEqualTo(aggregate.Id);
        await Assert.That(raised.OccurredOn).IsEqualTo(PlacedOn);
    }

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    public async Task Blank_reference_returns_a_validation_error_instead_of_throwing(string reference, CancellationToken cancellationToken)
    {
        var (sender, repository, unitOfWork) = Build();

        ErrorOr<Guid> result = await sender.Send(new PlaceEntityNameCommand(reference, PlacedOn), cancellationToken);

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError.Type).IsEqualTo(ErrorType.Validation);
        await Assert.That(repository.Added.Count).IsEqualTo(0);
        await Assert.That(unitOfWork.Saves).IsEqualTo(0);
    }

    [Test]
    public async Task Over_long_reference_returns_a_validation_error_instead_of_throwing(CancellationToken cancellationToken)
    {
        var (sender, _, _) = Build();

        ErrorOr<Guid> result = await sender.Send(new PlaceEntityNameCommand(new string('x', 65), PlacedOn), cancellationToken);

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError.Type).IsEqualTo(ErrorType.Validation);
    }

    /// <summary>
    /// The rule R7 exists for, proved rather than assumed. The dispatcher collects a post-commit
    /// handler failure instead of throwing it, so a command that saves and does not read the
    /// result answers success for work that did not happen. R7 only checks that the handler
    /// *takes* the result; this is what checks that it reads it.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_follow_up_handler_that_failed_is_reported_rather_than_swallowed(CancellationToken cancellationToken)
    {
        var dispatch = new HandlerFailsOnSave();
        var (sender, _, _) = Build(dispatch);

        ErrorOr<Guid> result = await sender.Send(new PlaceEntityNameCommand("reference-1", PlacedOn), cancellationToken);

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError.Code).IsEqualTo(EntityNameErrors.FollowUpIncomplete.Code);
    }

    private static (ISender Sender, FakeRepository Repository, FakeUnitOfWork UnitOfWork) Build(
        HandlerFailsOnSave? dispatchResult = null)
    {
        var repository = new FakeRepository();
        var unitOfWork = new FakeUnitOfWork(dispatchResult);
        var provider = new ServiceCollection()
            .AddLogging()

            // The host registers the mediator, its behaviours and the validators for every module
            // assembly it discovers; the module registers only what it owns. Compose both here, so
            // the pipeline under test is the one that runs in the host.
            .AddSharedApplication(typeof(PlaceEntityNameCommand).Assembly)
            .AddApplication()
            .AddSingleton<IRepository<Aggregate>>(repository)
            .AddSingleton<IUnitOfWork>(unitOfWork)
            .AddSingleton<IDomainEventDispatchResult>(dispatchResult ?? new HandlerFailsOnSave(failing: false))
            .AddSingleton(TimeProvider.System)
            .BuildServiceProvider();

        return (provider.GetRequiredService<ISender>(), repository, unitOfWork);
    }

    /// <summary>
    /// The dispatch outcome, as the real interceptor leaves it: empty until a save runs the
    /// handlers, and carrying a failure afterwards when <c>failing</c> is set. The handler reads
    /// the <em>delta</em> across its save, so an outcome that already carries a failure before
    /// the save proves nothing.
    /// </summary>
    /// <param name="failing">Whether the save should record a failed handler.</param>
    private sealed class HandlerFailsOnSave(bool failing = true) : IDomainEventDispatchResult
    {
        private readonly List<DomainEventHandlerFailure> _failures = [];

        public int Succeeded { get; private set; }

        public IReadOnlyList<DomainEventHandlerFailure> Failures => _failures;

        /// <summary>Called by the fake unit of work, because the save is what runs the handlers.</summary>
        public void Dispatch()
        {
            if (failing)
            {
                _failures.Add(new DomainEventHandlerFailure(
                    typeof(HandlerFailsOnSave),
                    new InvalidOperationException("The follow-up failed on purpose.")));
                return;
            }

            Succeeded++;
        }
    }

    private sealed class FakeRepository : IRepository<Aggregate>
    {
        public List<Aggregate> Added { get; } = [];

        public Task<Aggregate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Added.FirstOrDefault(a => a.Id == id));

        // A handler reads through EF's async operators, which refuse a plain in-memory query.
        // BuildMock() returns one backed by an async query provider.
        public IQueryable<Aggregate> GetQueryable() => Added.BuildMock();

        public IQueryable<Aggregate> GetTrackingQueryable() => Added.BuildMock();

        public void Add(Aggregate aggregate) => Added.Add(aggregate);

        public void Remove(Aggregate aggregate) => Added.Remove(aggregate);
    }

    private sealed class FakeUnitOfWork(HandlerFailsOnSave? dispatch = null) : IUnitOfWork
    {
        public int Saves { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            Saves++;

            // The save is what dispatches the domain events, so the stand-in does it here too.
            dispatch?.Dispatch();
            return Task.FromResult(1);
        }
    }
}
