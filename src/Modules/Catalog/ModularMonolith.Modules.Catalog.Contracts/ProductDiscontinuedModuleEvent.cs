namespace ModularMonolith.Modules.Catalog.Contracts;

/// <summary>The module event the Catalog publishes once a product is stored as discontinued.</summary>
/// <param name="ProductId">The discontinued product.</param>
public sealed record ProductDiscontinuedModuleEvent(Guid ProductId);
