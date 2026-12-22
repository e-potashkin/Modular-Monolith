using ModularMonolith.Modules.Catalog.Contracts;
using ModularMonolith.Modules.Catalog.Domain.Events;

namespace ModularMonolith.Modules.Catalog.Application.Commands.DiscontinueProduct;

/// <summary>
/// Translates the Catalog's own domain event into the module event other modules may handle. It
/// runs after the change is committed. If it fails, the request fails, the product stays
/// discontinued and no other module is told.
/// </summary>
/// <param name="eventBus">Carries the module event to its handlers, outside this request.</param>
public sealed class PublishProductDiscontinuedHandler(IEventBus eventBus)
    : INotificationHandler<DomainEventNotification<ProductDiscontinued>>
{
    /// <inheritdoc />
    public Task Handle(DomainEventNotification<ProductDiscontinued> notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        return eventBus.PublishAsync(
            new ProductDiscontinuedModuleEvent(notification.DomainEvent.ProductId),
            cancellationToken);
    }
}
