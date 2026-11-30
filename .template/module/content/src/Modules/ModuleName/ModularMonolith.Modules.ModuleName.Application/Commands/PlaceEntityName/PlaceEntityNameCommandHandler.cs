// SAMPLE: delete this file when you build your own module.
using ModularMonolith.Modules.ModuleName.Domain.Errors;
using Aggregate = global::ModularMonolith.Modules.ModuleName.Domain.Entities.EntityName;

namespace ModularMonolith.Modules.ModuleName.Application.Commands.PlaceEntityName;

/// <summary>Places the aggregate. It returns a result and does not validate: the validation behaviour already did.</summary>
/// <param name="repository">Stores the aggregate.</param>
/// <param name="unitOfWork">Commits the change and dispatches the raised events.</param>
/// <param name="dispatchResult">What the event handlers did after the commit, for this request.</param>
public sealed class PlaceEntityNameCommandHandler(
    IRepository<Aggregate> repository,
    IUnitOfWork unitOfWork,
    IDomainEventDispatchResult dispatchResult)
    : ICommandHandler<PlaceEntityNameCommand, Guid>
{
    /// <inheritdoc />
    public async Task<ErrorOr<Guid>> Handle(PlaceEntityNameCommand request, CancellationToken cancellationToken)
    {
        var aggregate = Aggregate.Place(request.Reference, request.PlacedOn);
        repository.Add(aggregate);

        // The delta, not the count: the accumulator is scoped, so another save in the same scope
        // must not make this command look like the one whose handler failed.
        var failuresBefore = dispatchResult.Failures.Count;

        await unitOfWork.SaveChangesAsync(cancellationToken);

        // The save is what runs the domain-event handlers, and the dispatcher collects their
        // failures rather than throwing them. Nothing else reports them, so a command that saves
        // and never reads this answers success for work that did not happen. An architecture test
        // (R7) enforces that every saving command handler *takes* the result; the unit test
        // beside this one, which fails a handler on purpose, is what proves it is read.
        //
        // Answering is the floor. A money-critical flow records that the work is owed and retries
        // it, rather than leaving the caller to notice — see the Orders module for that treatment.
        return dispatchResult.Failures.Count > failuresBefore
            ? EntityNameErrors.FollowUpIncompleteFor(aggregate.Id)
            : aggregate.Id;
    }
}
