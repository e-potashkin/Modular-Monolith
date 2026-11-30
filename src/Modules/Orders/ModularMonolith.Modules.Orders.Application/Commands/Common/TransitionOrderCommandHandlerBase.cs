using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;

namespace ModularMonolith.Modules.Orders.Application.Commands.Common;

/// <summary>
/// The lifecycle move shared by confirm and cancel: load the order tracked, ask the aggregate
/// whether the move is allowed, apply it, save once, and report a follow-up that failed after the
/// commit.
/// <para>
/// The two commands differ in three things — the status they move to, the aggregate method that
/// moves there, and the log event they write — and in nothing else. They were written as
/// near-identical twins, which is how a rule comes to be fixed in one and missed in the other:
/// the review that added the follow-up report (AC-13) had to add it twice, and the one that
/// changed the failure count from absolute to delta had to change it twice. A subclass now
/// supplies the three differences and inherits the rest.
/// </para>
/// <para>
/// Placement is deliberately not a subclass. It is not a transition: it inserts rather than moves,
/// it is retry-safe where AC-06 refuses a repeated transition, and its recovery paths have no
/// counterpart here. Folding it in would mean a base with branches for one caller.
/// </para>
/// </summary>
/// <typeparam name="TCommand">The command this handler answers.</typeparam>
/// <param name="repository">Reads and stores the aggregate.</param>
/// <param name="unitOfWork">Commits the change and dispatches the raised events.</param>
/// <param name="dispatchResult">Carries what the dispatcher's handlers did, so a follow-up failure is reported rather than lost.</param>
/// <param name="timeProvider">Supplies the moment of the change, which is the system's and never the caller's.</param>
public abstract class TransitionOrderCommandHandlerBase<TCommand>(
    IRepository<Order> repository,
    IUnitOfWork unitOfWork,
    IDomainEventDispatchResult dispatchResult,
    TimeProvider timeProvider)
    : ICommandHandler<TCommand>
    where TCommand : ICommand
{
    /// <summary>The status this move takes the order to, which the aggregate's guard is asked about.</summary>
    protected abstract OrderStatus Target { get; }

    /// <inheritdoc />
    public async Task<ErrorOr<Success>> Handle(TCommand request, CancellationToken cancellationToken)
    {
        var orderId = OrderIdOf(request);

        var order = await repository.GetByIdAsync(orderId, cancellationToken);
        if (order is null)
        {
            return Refuse(orderId, OrderErrors.OrderNotFound);
        }

        if (!order.IsValidTransition(Target))
        {
            return Refuse(order.Id, OrderErrors.StateTransitionNotAllowed);
        }

        Apply(order, timeProvider.GetUtcNow());

        // The delta, not the absolute count: the accumulator is scoped, and another context saving
        // in the same scope must not make this move look like the one whose handler failed.
        var failuresBefore = dispatchResult.Failures.Count;

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Deliberately NOT retried (ADR-0003): the loser must be told to read the order again,
            // because the winner's change may have made this move invalid.
            return Refuse(order.Id, OrderErrors.OrderChangedConcurrently);
        }

        // AC-13: the save committed, so the move is stored; a handler that then failed still makes
        // the action the caller asked for report failure. The caller cannot repeat the move to
        // re-run that work — AC-06 refuses a repeated transition — so the code promises no retry.
        if (dispatchResult.Failures.Count > failuresBefore)
        {
            return Refuse(order.Id, OrderErrors.TransitionFollowUpIncompleteFor(order.Id));
        }

        return Result.Success;
    }

    /// <summary>The order this command names.</summary>
    /// <param name="request">The command.</param>
    /// <returns>The identifier it carries.</returns>
    protected abstract Guid OrderIdOf(TCommand request);

    /// <summary>Applies the move through the aggregate's own named method.</summary>
    /// <param name="order">The order to move.</param>
    /// <param name="at">The moment of the change.</param>
    protected abstract void Apply(Order order, DateTimeOffset at);

    /// <summary>Writes this command's one warning, carrying the identifier and the error code only.</summary>
    /// <param name="orderId">The order the answer names.</param>
    /// <param name="errorCode">The code answered.</param>
    protected abstract void LogRefusal(Guid orderId, string errorCode);

    private Error Refuse(Guid orderId, Error error)
    {
        LogRefusal(orderId, error.Code);
        return error;
    }
}
