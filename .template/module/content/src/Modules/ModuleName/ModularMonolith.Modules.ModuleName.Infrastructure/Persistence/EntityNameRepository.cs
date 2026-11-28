// SAMPLE: delete this file when you build your own module.
using ModularMonolith.SharedKernel.Application.Persistence;
using Aggregate = global::ModularMonolith.Modules.ModuleName.Domain.EntityName;

namespace ModularMonolith.Modules.ModuleName.Infrastructure;

/// <summary>Stores the example aggregate through the module's context.</summary>
/// <param name="context">The module's context.</param>
public sealed class EntityNameRepository(ModuleNameDbContext context) : IRepository<Aggregate>
{
    /// <inheritdoc />
    public Task<Aggregate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Set<Aggregate>().FindAsync([id], cancellationToken).AsTask();

    /// <inheritdoc />
    public void Add(Aggregate aggregate) => context.Set<Aggregate>().Add(aggregate);

    /// <inheritdoc />
    public void Remove(Aggregate aggregate) => context.Set<Aggregate>().Remove(aggregate);
}
