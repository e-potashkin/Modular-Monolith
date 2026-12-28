using ErrorOr;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using MockQueryable;
using ModularMonolith.Modules.ModuleName.Application;
using ModularMonolith.Modules.ModuleName.Application.Commands.PlaceEntityName;
using ModularMonolith.Modules.ModuleName.Application.Common;
using ModularMonolith.Modules.ModuleName.Domain.Entities;
using ModularMonolith.SharedKernel.Application;
using ModularMonolith.SharedKernel.Application.Persistence;

namespace ModularMonolith.Modules.ModuleName.UnitTests;

public sealed class PlaceEntityNameTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);

    [Test]
    public async Task Valid_command_returns_the_new_identifier_and_stores_a_v7_aggregate(CancellationToken cancellationToken)
    {
        var (sender, repository, unitOfWork) = Build();

        ErrorOr<Guid> result = await sender.Send(new PlaceEntityNameCommand("item-1"), cancellationToken);

        await Assert.That(result.IsError).IsFalse();
        var stored = repository.Added.Single();
        await Assert.That(result.Value).IsEqualTo(stored.Id);
        await Assert.That(stored.Id.Version).IsEqualTo(7);
        await Assert.That(stored.Name.Value).IsEqualTo("item-1");
        await Assert.That(stored.PlacedOn).IsEqualTo(Now);
        await Assert.That(unitOfWork.Saves).IsEqualTo(1);
    }

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    public async Task Blank_name_returns_a_validation_error_instead_of_throwing(string name, CancellationToken cancellationToken)
    {
        var (sender, repository, unitOfWork) = Build();

        ErrorOr<Guid> result = await sender.Send(new PlaceEntityNameCommand(name), cancellationToken);

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError.Type).IsEqualTo(ErrorType.Validation);
        await Assert.That(repository.Added.Count).IsEqualTo(0);
        await Assert.That(unitOfWork.Saves).IsEqualTo(0);
    }

    [Test]
    public async Task Over_long_name_returns_a_validation_error_instead_of_throwing(CancellationToken cancellationToken)
    {
        var (sender, _, _) = Build();

        ErrorOr<Guid> result = await sender.Send(new PlaceEntityNameCommand(new string('x', 65)), cancellationToken);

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
            .AddSharedApplication(typeof(PlaceEntityNameCommand).Assembly)
            .AddApplication()
            .AddSingleton<IRepository<EntityName>>(repository)
            .AddSingleton<IUnitOfWork>(unitOfWork)
            .AddSingleton<TimeProvider>(new FixedTimeProvider(Now))
            .BuildServiceProvider();

        return (provider.GetRequiredService<ISender>(), repository, unitOfWork);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakeRepository : IRepository<EntityName>
    {
        public List<EntityName> Added { get; } = [];

        public Task<EntityName?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Added.FirstOrDefault(a => a.Id == id));

        // A handler reads through EF's async operators, which refuse a plain in-memory query.
        // BuildMock() returns one backed by an async query provider.
        public IQueryable<EntityName> GetQueryable() => Added.BuildMock();

        public IQueryable<EntityName> GetTrackingQueryable() => Added.BuildMock();

        public void Add(EntityName aggregate) => Added.Add(aggregate);

        public void Remove(EntityName aggregate) => Added.Remove(aggregate);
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
