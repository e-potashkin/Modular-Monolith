namespace ModularMonolith.Modules.Catalog.Domain.Events;

/// <summary>Raised when a product is discontinued.</summary>
/// <param name="ProductId">The identifier of the discontinued product.</param>
/// <param name="OccurredOn">When the product was discontinued.</param>
public sealed record ProductDiscontinued(Guid ProductId, DateTimeOffset OccurredOn) : DomainEvent(OccurredOn);
