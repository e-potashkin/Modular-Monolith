using Microsoft.EntityFrameworkCore;
using ModularMonolith.SharedKernel.Application.Persistence;
using ModularMonolith.SharedKernel.Domain.Abstractions;

namespace ModularMonolith.SharedKernel.Infrastructure.Persistence;

/// <summary>Stores aggregates of one type through a module's context.</summary>
/// <typeparam name="TAggregate">The aggregate stored.</typeparam>
/// <param name="context">The module's context.</param>
public class Repository<TAggregate>(DbContext context) : IRepository<TAggregate>
    where TAggregate : AggregateRoot
{
    /// <inheritdoc />
    public Task<TAggregate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Set<TAggregate>().FindAsync([id], cancellationToken).AsTask();

    /// <inheritdoc />
    public IQueryable<TAggregate> GetQueryable() => context.Set<TAggregate>().AsNoTracking();

    /// <inheritdoc />
    public IQueryable<TAggregate> GetTrackingQueryable() => context.Set<TAggregate>();

    /// <inheritdoc />
    public void Add(TAggregate aggregate) => context.Set<TAggregate>().Add(aggregate);

    /// <inheritdoc />
    public void Remove(TAggregate aggregate) => context.Set<TAggregate>().Remove(aggregate);
}
