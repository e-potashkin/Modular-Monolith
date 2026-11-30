using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Application.Persistence;
using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Entities.Order;

namespace ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder;

/// <summary>
/// Places the order, safely under retry. It returns a result and does not validate: the validation
/// behaviour already did. It opens no transaction of its own, because the event dispatcher defers
/// while one is open and the placed event would never be delivered.
/// </summary>
/// <param name="repository">Reads and stores the aggregate.</param>
/// <param name="unitOfWork">Commits the change and dispatches the raised events.</param>
/// <param name="dispatchResult">What the event handlers did after the commit, for this request.</param>
/// <param name="scopeFactory">Reaches a clean context for the read after a lost race.</param>
/// <param name="timeProvider">Supplies the placement moment, which is the system's and never the caller's.</param>
/// <param name="logger">Receives one warning per refusal, with identifiers and codes only.</param>
public sealed class PlaceOrderCommandHandler(
    IRepository<Aggregate> repository,
    IUnitOfWork unitOfWork,
    IDomainEventDispatchResult dispatchResult,
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<PlaceOrderCommandHandler> logger)
    : ICommandHandler<PlaceOrderCommand, Guid>
{
    // PostgreSQL's SQLSTATE for a unique violation. Nothing else may take the recovery path.
    private const string UniqueViolation = "23505";

    /// <inheritdoc />
    public async Task<ErrorOr<Guid>> Handle(PlaceOrderCommand request, CancellationToken cancellationToken)
    {
        // Untracked, joined with its lines in one statement: the happy path issues this read and the write.
        var existing = await repository.GetQueryable()
            .Where(order => order.Reference == request.Reference)
            .FirstOrDefaultAsync(cancellationToken);

        if (existing is not null)
        {
            return await ResolveExistingAsync(existing, request, cancellationToken);
        }

        var placed = Aggregate.Place(request.Reference, request.Lines, timeProvider.GetUtcNow());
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
            return await ResolveLostRaceAsync(request, ex, cancellationToken);
        }

        if (dispatchResult.Failures.Count > 0)
        {
            aggregate.MarkFollowUpPending();
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return FollowUpIncomplete(aggregate.Id);
        }

        return aggregate.Id;
    }

    // The same reference, and one placement: a match answers with the first identifier, unless the
    // first attempt left follow-up work owing, which this retry attempts again.
    private async Task<ErrorOr<Guid>> ResolveExistingAsync(
        Aggregate existing,
        PlaceOrderCommand request,
        CancellationToken cancellationToken)
    {
        if (!existing.HasSameLines(request.Lines))
        {
            return Refuse(existing.Id, OrderErrors.ReferenceAlreadyUsed);
        }

        if (!existing.FollowUpPending)
        {
            return existing.Id;
        }

        // Tracked: the save is the only way back into the dispatcher, and the mark is cleared on it.
        var tracked = await repository.GetByIdAsync(existing.Id, cancellationToken);
        if (tracked is null)
        {
            return Refuse(existing.Id, OrderErrors.OrderNotFound);
        }

        var failuresBefore = dispatchResult.Failures.Count;
        tracked.ReraisePlaced();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (dispatchResult.Failures.Count > failuresBefore)
        {
            return FollowUpIncomplete(tracked.Id);
        }

        tracked.ClearFollowUpPending();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return tracked.Id;
    }

    // The unique index refused the insert: another attempt took the reference between our read and
    // our write. PostgreSQL aborts the whole transaction on that error, and this context's tracker
    // still holds the rejected insert, so the winner is read through a fresh scope's context.
    private async Task<ErrorOr<Guid>> ResolveLostRaceAsync(
        PlaceOrderCommand request,
        DbUpdateException violation,
        CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var winner = await scope.ServiceProvider.GetRequiredService<IRepository<Aggregate>>()
            .GetQueryable()
            .Where(order => order.Reference == request.Reference)
            .FirstOrDefaultAsync(cancellationToken);

        if (winner is null)
        {
            // The violation was not the reference's index (or the winner is already gone): not ours to hide.
            throw new InvalidOperationException("A unique violation was reported but no order holds the reference.", violation);
        }

        return winner.HasSameLines(request.Lines) ? winner.Id : Refuse(winner.Id, OrderErrors.ReferenceAlreadyUsed);
    }

    private Error Refuse(Guid orderId, Error error)
    {
        PlaceOrderCommandHandlerLogMessages.PlacementRefused(logger, orderId, error.Code);
        return error;
    }

    private Error FollowUpIncomplete(Guid orderId) =>
        Refuse(orderId, OrderErrors.FollowUpIncompleteFor(orderId));
}
