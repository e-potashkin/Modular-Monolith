using ModularMonolith.Modules.Orders.Application.Commands.Common;
using ModularMonolith.Modules.Orders.Domain.Entities;

namespace ModularMonolith.Modules.Orders.Application.Commands.ConfirmOrder;

/// <summary>
/// Confirms the order. The lifecycle move itself is the shared one — see
/// <see cref="TransitionOrderCommandHandlerBase{TCommand}"/>; this type supplies only what makes
/// it a confirmation.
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
    : TransitionOrderCommandHandlerBase<ConfirmOrderCommand>(repository, unitOfWork, dispatchResult, timeProvider)
{
    /// <inheritdoc />
    protected override OrderStatus Target => OrderStatus.Confirmed;

    /// <inheritdoc />
    protected override Guid OrderIdOf(ConfirmOrderCommand request) => request.OrderId;

    /// <inheritdoc />
    protected override void Apply(Order order, DateTimeOffset at) => order.Confirm(at);

    /// <inheritdoc />
    protected override void LogRefusal(Guid orderId, string errorCode) =>
        ConfirmOrderCommandHandlerLogMessages.ConfirmRefused(logger, orderId, errorCode);
}
