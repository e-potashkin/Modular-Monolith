// SA1649 asks for one type per file named after it. These files deliberately group a few
// small, closely related contracts that are read together. The rule still applies
// everywhere else; remove this suppression if the group is ever split.
#pragma warning disable SA1649
using ModularMonolith.SharedKernel.Domain.Abstractions;

namespace ModularMonolith.SharedKernel.Application.Persistence;

/// <summary>Reads and writes aggregates of one type.</summary>
/// <typeparam name="TAggregate">The aggregate stored.</typeparam>
public interface IRepository<TAggregate>
    where TAggregate : AggregateRoot
{
    /// <summary>Finds an aggregate by its identity.</summary>
    /// <param name="id">The identity to look for.</param>
    /// <param name="cancellationToken">Observed while reading.</param>
    /// <returns>The aggregate, or <see langword="null"/> when no aggregate has that identity.</returns>
    Task<TAggregate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Adds a new aggregate.</summary>
    /// <param name="aggregate">The aggregate to add.</param>
    void Add(TAggregate aggregate);

    /// <summary>Removes an aggregate.</summary>
    /// <param name="aggregate">The aggregate to remove.</param>
    void Remove(TAggregate aggregate);
}

/// <summary>
/// Commits a module's pending changes as one transaction and dispatches the domain events the
/// saved aggregates raised.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>Commits the pending changes and dispatches the raised domain events.</summary>
    /// <param name="cancellationToken">Observed while committing.</param>
    /// <returns>The number of state entries written.</returns>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
