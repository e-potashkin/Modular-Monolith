namespace ModularMonolith.Modules.Catalog.Domain.Events;

/// <summary>Raised when a product is added to the catalog.</summary>
/// <param name="ProductId">The identifier of the added product.</param>
/// <param name="OccurredOn">When the product was added.</param>
public sealed record ProductAdded(Guid ProductId, DateTimeOffset OccurredOn) : DomainEvent(OccurredOn);
