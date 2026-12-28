// SAMPLE: delete this file when you build your own module.
using ModularMonolith.Modules.ModuleName.Application.Common;
using ModularMonolith.Modules.ModuleName.Domain.Entities;

namespace ModularMonolith.Modules.ModuleName.Application.Commands.PlaceEntityName;

/// <summary>
/// Places the aggregate: build it through the factory, store it, save once. The factory refuses a wrong
/// aggregate, and the handler returns its reasons.
/// </summary>
/// <param name="repository">Stores the aggregate.</param>
/// <param name="unitOfWork">Commits the change and dispatches the raised events.</param>
/// <param name="timeProvider">Supplies the placement moment, which is the system's and never the caller's.</param>
public sealed class PlaceEntityNameCommandHandler(
    IRepository<EntityName> repository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<PlaceEntityNameCommand, Guid>
{
    /// <inheritdoc />
    public async Task<ErrorOr<Guid>> Handle(PlaceEntityNameCommand request, CancellationToken cancellationToken)
    {
        var aggregate = EntityName.Place(request.Name, timeProvider.GetUtcNow());
        if (aggregate.IsError)
        {
            return aggregate.Errors;
        }

        repository.Add(aggregate.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return aggregate.Value.Id;
    }
}
