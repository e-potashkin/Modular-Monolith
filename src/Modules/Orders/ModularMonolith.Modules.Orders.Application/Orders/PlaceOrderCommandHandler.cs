// SAMPLE: delete this file when you build your own module.
using ErrorOr;
using ModularMonolith.Modules.Orders.Domain;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Application.Persistence;
using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Order;

namespace ModularMonolith.Modules.Orders.Application;

/// <summary>Places the aggregate. It returns a result and does not validate: the validation behaviour already did.</summary>
/// <param name="repository">Stores the aggregate.</param>
/// <param name="unitOfWork">Commits the change.</param>
public sealed class PlaceOrderCommandHandler(IRepository<Aggregate> repository, IUnitOfWork unitOfWork)
    : ICommandHandler<PlaceOrderCommand, Guid>
{
    /// <inheritdoc />
    public async Task<ErrorOr<Guid>> Handle(PlaceOrderCommand request, CancellationToken cancellationToken)
    {
        // Interim: a single placeholder line keeps the sample command compiling. The placement
        // command carries real lines in T7/T8, which replace this.
        var placed = Aggregate.Place(request.Reference, [new OrderLine(Guid.CreateVersion7(), 1)], request.PlacedOn);
        if (placed.IsError)
        {
            return placed.Errors;
        }

        var aggregate = placed.Value;
        repository.Add(aggregate);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return aggregate.Id;
    }
}
