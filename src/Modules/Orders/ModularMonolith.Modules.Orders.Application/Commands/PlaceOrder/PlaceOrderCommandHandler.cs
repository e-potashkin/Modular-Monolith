using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.Orders.Domain.Errors;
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
    //
    // Not every unique violation is the reference index, though — the order-lines composite key
    // raises the same SQLSTATE. Telling them apart by constraint name would mean naming the
    // provider's exception type here, which this layer must not reference, so the recovery read is
    // what distinguishes them instead: no order holding the reference means the violation was not
    // ours, and ResolveLostRaceAsync rethrows the original rather than inventing a cause.
    private const string UniqueViolation = "23505";

    // How many times the unfinished-follow-up mark is re-read and re-applied against a rival that
    // moves the row first. Bounded, because a caller is waiting and a rival that wins three races
    // in a row is not one more attempt away from losing.
    private const int MarkAttempts = 3;

    /// <inheritdoc />
    public async Task<ErrorOr<Guid>> Handle(PlaceOrderCommand request, CancellationToken cancellationToken)
    {
        // Tracked, joined with its lines in one statement: the happy path issues this read and the
        // write, and a retry that owes follow-up work needs the same row tracked to re-raise on it.
        // One read serves both, which is what sad.md §6 flow 2 draws and what keeps the retry
        // inside the round-trip budget. On the happy path it tracks nothing, because it finds
        // nothing; on a healthy retry it tracks one aggregate that is never modified.
        var existing = await repository.GetTrackingQueryable()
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

        // The delta, not the count: the accumulator is scoped, and another context saving in the
        // same scope must not make this placement look like the one whose handler failed.
        var failuresBefore = dispatchResult.Failures.Count;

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

        if (dispatchResult.Failures.Count > failuresBefore)
        {
            aggregate.MarkFollowUpPending();

            // CancellationToken.None, deliberately: the order is already committed, and this write
            // is the only record that its follow-up is owed. A caller that disconnects mid-handler
            // would otherwise cancel it, leaving an order that looks healthy in every query while
            // the work is lost — and the next retry would report success and never redo it.
            try
            {
                await unitOfWork.SaveChangesAsync(CancellationToken.None);
            }
            catch (DbUpdateConcurrencyException)
            {
                return await ReapplyMarkAsync(aggregate.Id);
            }

            return FollowUpIncomplete(aggregate.Id);
        }

        return aggregate.Id;
    }

    // The row moved between the insert's commit and the mark, so the mark's token was stale. This
    // is the case `.claude/rules/database.md` names for a bounded retry: the mark asserts that
    // follow-up work is owed, which is still true of the row however the rival left it, so
    // re-reading and re-applying is correct rather than a guess. Returning the error instead would
    // read tidily and still write no mark — and an order with no mark is one the next retry
    // reports success for while the work stays undone, which is the whole failure AC-13b exists to
    // prevent. Each attempt takes a clean scope, because this context's tracker holds the stale
    // aggregate and a re-query would hand it straight back.
    private async Task<ErrorOr<Guid>> ReapplyMarkAsync(Guid orderId)
    {
        for (var attempt = 0; attempt < MarkAttempts; attempt++)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var repositoryInScope = scope.ServiceProvider.GetRequiredService<IRepository<Aggregate>>();

            var order = await repositoryInScope.GetTrackingQueryable()
                .Where(candidate => candidate.Id == orderId)
                .FirstOrDefaultAsync(CancellationToken.None);

            if (order is null)
            {
                // Nothing left to mark. Something removed the order after we stored it, and saying
                // its follow-up is owed would name an order the caller can no longer read.
                return Refuse(orderId, OrderErrors.OrderChangedConcurrently);
            }

            order.MarkFollowUpPending();

            try
            {
                await scope.ServiceProvider.GetRequiredService<IUnitOfWork>()
                    .SaveChangesAsync(CancellationToken.None);
                return FollowUpIncomplete(orderId);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Lost again. Another attempt re-reads the row as it now is.
            }
        }

        // The budget is spent and the mark is genuinely unwritten. Be clear about what this costs:
        // the owed work is lost on this path whatever is returned, because a later retry reads a
        // healthy order and reports success. This answer is the only notice the work exists, so it
        // says the one thing that is true — the order moved under us — rather than claiming the
        // follow-up is recorded as owed, which would invite exactly the retry that runs nothing.
        // AC-13b names this path and the contract's 409 separates it from the recoverable case.
        return Refuse(orderId, OrderErrors.OrderChangedConcurrently);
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

        // `existing` is already tracked — the one read above is a tracking read, precisely so this
        // path needs no second one. The save is the only way back into the dispatcher.
        var tracked = existing;

        var failuresBefore = dispatchResult.Failures.Count;
        tracked.ReraisePlaced();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (dispatchResult.Failures.Count > failuresBefore)
        {
            return FollowUpIncomplete(tracked.Id);
        }

        tracked.ClearFollowUpPending();

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // The owed work ran; only the mark is stale, because something moved the row while the
            // handler did. Returning the catalog error keeps this an expected failure rather than
            // an unmapped 500 for a request that finished its job. The mark is still set, so a
            // further retry re-raises and runs the handler again — the work must be safe to
            // repeat, which AC-13b already requires of it.
            return Refuse(tracked.Id, OrderErrors.OrderChangedConcurrently);
        }

        return tracked.Id;
    }

    // The unique index refused the insert: another attempt took the reference between our read and
    // our write. PostgreSQL aborts the whole transaction on that error, and this context's tracker
    // still holds the rejected insert, so the winner is read through a fresh scope's context.
    private async Task<ErrorOr<Guid>?> ResolveLostRaceAsync(
        PlaceOrderCommand request,
        CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var winner = await scope.ServiceProvider.GetRequiredService<IRepository<Aggregate>>()
            .GetQueryable()
            .Where(order => order.Reference == request.Reference)
            .FirstOrDefaultAsync(cancellationToken);

        if (winner is null)
        {
            // Not ours to hide. The caller rethrows the original, which keeps its stack trace.
            return null;
        }

        if (!winner.HasSameLines(request.Lines))
        {
            return Refuse(winner.Id, OrderErrors.ReferenceAlreadyUsed);
        }

        // AC-04's one exception applies to the loser too (AC-13b). Answering success here would
        // tell the caller the work is done and stop it retrying, and the winner's owed follow-up
        // would never run again. Report it incomplete so the caller retries into the re-raise path.
        return winner.FollowUpPending ? FollowUpIncomplete(winner.Id) : winner.Id;
    }

    private Error Refuse(Guid orderId, Error error)
    {
        PlaceOrderCommandHandlerLogMessages.PlacementRefused(logger, orderId, error.Code);
        return error;
    }

    private Error FollowUpIncomplete(Guid orderId) =>
        Refuse(orderId, OrderErrors.FollowUpIncompleteFor(orderId));
}
