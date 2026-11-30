// SAMPLE: delete this file when you build your own module.
using ModularMonolith.Modules.ModuleName.Domain.Entities;
using ModularMonolith.Modules.ModuleName.Domain.Errors;

namespace ModularMonolith.Modules.ModuleName.Application.Commands.PlaceEntityName;

/// <summary>Places the aggregate. It returns a result and does not validate: the validation behaviour already did.</summary>
/// <param name="repository">Stores the aggregate.</param>
/// <param name="unitOfWork">Commits the change and dispatches the raised events.</param>
/// <param name="dispatchResult">What the event handlers did after the commit, for this request.</param>
public sealed class PlaceEntityNameCommandHandler(
    IRepository<EntityName> repository,
    IUnitOfWork unitOfWork,
    IDomainEventDispatchResult dispatchResult)
    : ICommandHandler<PlaceEntityNameCommand, Guid>
{
    /// <inheritdoc />
    public async Task<ErrorOr<Guid>> Handle(PlaceEntityNameCommand request, CancellationToken cancellationToken)
    {
        var aggregate = EntityName.Place(request.Reference, request.PlacedOn);
        repository.Add(aggregate);

        // The save is what runs the domain-event handlers, and the dispatcher collects their
        // failures rather than throwing them. Nothing else reports them, so a command that saves
        // and never reads this answers success for work that did not happen. An architecture test
        // (R7) enforces that every saving command handler *takes* the result; the unit test
        // beside this one, which fails a handler on purpose, is what proves it is read.
        //
        // Save through this extension rather than SaveChangesAsync: the accumulator is scoped, so
        // only the change across the save tells this command's failure from another save's.
        //
        // Answering is the floor. A money-critical flow records that the work is owed and retries
        // it, rather than leaving the caller to notice — see the Orders module for that treatment.
        return await unitOfWork.SaveReportingFollowUpFailureAsync(dispatchResult, cancellationToken)
            ? EntityNameErrors.FollowUpIncompleteFor(aggregate.Id)
            : aggregate.Id;
    }
}
