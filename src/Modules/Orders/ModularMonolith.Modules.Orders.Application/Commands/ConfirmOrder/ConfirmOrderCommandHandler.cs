using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;

namespace ModularMonolith.Modules.Orders.Application.Commands.ConfirmOrder;

/// <summary>
/// Confirms the order: load it tracked, ask the aggregate whether the move is allowed, apply it,
/// save once, and report a follow-up that failed after the commit.
/// <para>
/// <see cref="CancelOrder.CancelOrderCommandHandler"/> has the same shape on purpose. A handler
/// reads top to bottom with no base class to open, so a change to the shared steps — the
/// concurrency answer, the follow-up report — is made in both.
/// </para>
/// </summary>
/// <param name="repository">Reads and stores the aggregate.</param>
/// <param name="unitOfWork">Commits the change and dispatches the raised events.</param>
/// <param name="dispatchResult">Carries what the dispatcher's handlers did, so a follow-up failure is reported rather than lost.</param>
/// <param name="timeProvider">Supplies the moment of the change, which is the system's and never the caller's.</param>
/// <param name="logger">Receives one warning per answer, with identifiers and codes only.</param>
public sealed class ConfirmOrderCommandHandler(
    IRepository<Order> repository,
    IUnitOfWork unitOfWork,
    IDomainEventDispatchResult dispatchResult,
    TimeProvider timeProvider,
    ILogger<ConfirmOrderCommandHandler> logger)
    : ICommandHandler<ConfirmOrderCommand>
{
    /// <inheritdoc />
    public async Task<ErrorOr<Success>> Handle(ConfirmOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await repository.GetByIdAsync(request.OrderId, cancellationToken);
        if (order is null)
        {
            return Refuse(request.OrderId, OrderErrors.OrderNotFound);
        }

        if (!order.IsValidTransition(OrderStatus.Confirmed))
        {
            return Refuse(order.Id, OrderErrors.StateTransitionNotAllowed);
        }

        order.Confirm(timeProvider.GetUtcNow());

        bool followUpFailed;

        try
        {
            followUpFailed = await unitOfWork.SaveReportingFollowUpFailureAsync(dispatchResult, cancellationToken);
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
        if (followUpFailed)
        {
            return Refuse(order.Id, OrderErrors.TransitionFollowUpIncompleteFor(order.Id));
        }

        return Result.Success;
    }

    private Error Refuse(Guid orderId, Error error)
    {
        ConfirmOrderCommandHandlerLogMessages.ConfirmRefused(logger, orderId, error.Code);
        return error;
    }
}
