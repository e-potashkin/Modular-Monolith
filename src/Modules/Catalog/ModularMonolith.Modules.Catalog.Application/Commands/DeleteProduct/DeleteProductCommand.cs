namespace ModularMonolith.Modules.Catalog.Application.Commands.DeleteProduct;

/// <summary>Removes a product from the catalog, whatever its status.</summary>
/// <param name="ProductId">The product to delete.</param>
public sealed record DeleteProductCommand(Guid ProductId) : ICommand;
