using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;

namespace ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder;

/// <summary>
/// Places the order, safely under retry. It returns a result and does not validate: the validation
/// behaviour already did. It opens no transaction of its own, because the event dispatcher defers
/// while one is open and the placed event would never be delivered.
/// </summary>
/// <param name="repository">Reads and stores the aggregate.</param>
/// <param name="unitOfWork">Commits the change and dispatches the raised events.</param>
/// <param name="scopeFactory">Reaches a clean context for the read after a lost race.</param>
/// <param name="timeProvider">Supplies the placement moment, which is the system's and never the caller's.</param>
/// <param name="logger">Receives one warning per refusal, with identifiers and codes only.</param>
public sealed class PlaceOrderCommandHandler(
    IRepository<Order> repository,
    IUnitOfWork unitOfWork,
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<PlaceOrderCommandHandler> logger)
    : ICommandHandler<PlaceOrderCommand, Guid>
{
    // PostgreSQL's SQLSTATE for a unique violation. Nothing else may take the recovery path.
    //
    // Not every unique violation is the reference index, though — the order-lines composite key
    // raises the same SQLSTATE. Telling them apart by constraint name would mean naming the
    // provider's exception type here, which this layer must not reference, so the recovery read is
    // what distinguishes them instead: no order holding the reference means the violation was not
    // ours, and ResolveLostRaceAsync rethrows the original rather than inventing a cause.
    private const string UniqueViolation = "23505";

    /// <inheritdoc />
    public async Task<ErrorOr<Guid>> Handle(PlaceOrderCommand request, CancellationToken cancellationToken)
    {
        var existing = await repository.GetQueryable()
            .Where(order => order.Reference == request.Reference)
            .FirstOrDefaultAsync(cancellationToken);

        if (existing is not null)
        {
            return ResolveExisting(existing, request);
        }

        var placed = Order.Place(request.Reference, request.Lines, timeProvider.GetUtcNow());
        if (placed.IsError)
        {
            return placed.Errors;
        }

        var aggregate = placed.Value;
        repository.Add(aggregate);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is System.Data.Common.DbException { SqlState: UniqueViolation })
        {
            var recovered = await ResolveLostRaceAsync(request, cancellationToken);
            if (recovered is null)
            {
                // Not the reference's index after all — the order-lines key raises the same
                // SQLSTATE — or the winner is already gone. A bare throw keeps the original's
                // stack trace, so the failure surfaces as itself rather than under a guessed cause.
                throw;
            }

            return recovered.Value;
        }

        return aggregate.Id;
    }

    // The same reference, and one placement: a match answers with the first identifier.
    private ErrorOr<Guid> ResolveExisting(Order existing, PlaceOrderCommand request) =>
        existing.HasSameLines(request.Lines)
            ? existing.Id
            : Refuse(existing.Id, OrderErrors.ReferenceAlreadyUsed);

    // The unique index refused the insert: another attempt took the reference between our read and
    // our write. PostgreSQL aborts the whole transaction on that error, and this context's tracker
    // still holds the rejected insert, so the winner is read through a fresh scope's context.
    private async Task<ErrorOr<Guid>?> ResolveLostRaceAsync(
        PlaceOrderCommand request,
        CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var winner = await scope.ServiceProvider.GetRequiredService<IRepository<Order>>()
            .GetQueryable()
            .Where(order => order.Reference == request.Reference)
            .FirstOrDefaultAsync(cancellationToken);

        // No winner means the violation was not ours to hide. The caller rethrows the original.
        return winner is null ? (ErrorOr<Guid>?)null : ResolveExisting(winner, request);
    }

    private Error Refuse(Guid orderId, Error error)
    {
        PlaceOrderCommandHandlerLogMessages.PlacementRefused(logger, orderId, error.Code);
        return error;
    }
}
