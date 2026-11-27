// SAMPLE: delete this file when you build your own module.
using ErrorOr;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Application.Persistence;
using Aggregate = global::ModularMonolith.Modules.ModuleName.Domain.EntityName;

namespace ModularMonolith.Modules.ModuleName.Application;

/// <summary>Places the aggregate. It returns a result and does not validate: the validation behaviour already did.</summary>
/// <param name="repository">Stores the aggregate.</param>
/// <param name="unitOfWork">Commits the change.</param>
public sealed class PlaceEntityNameCommandHandler(IRepository<Aggregate> repository, IUnitOfWork unitOfWork)
    : ICommandHandler<PlaceEntityNameCommand, Guid>
{
    /// <inheritdoc />
    public async Task<ErrorOr<Guid>> Handle(PlaceEntityNameCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var aggregate = Aggregate.Place(request.Reference, request.PlacedOn);
        repository.Add(aggregate);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return aggregate.Id;
    }
}
