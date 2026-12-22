namespace ModularMonolith.Modules.Catalog.Application.Commands.DiscontinueProduct;

/// <summary>Discontinues an active product. Discontinued is final.</summary>
/// <param name="ProductId">The product to discontinue.</param>
public sealed record DiscontinueProductCommand(Guid ProductId) : ICommand;
