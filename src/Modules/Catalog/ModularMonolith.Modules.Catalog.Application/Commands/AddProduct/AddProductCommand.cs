namespace ModularMonolith.Modules.Catalog.Application.Commands.AddProduct;

/// <summary>Adds an active product to the catalog.</summary>
/// <param name="Name">The product's name: 1 to 200 characters, not blank.</param>
/// <param name="Price">The price of one unit. It must not be negative.</param>
public sealed record AddProductCommand(string Name, decimal Price) : ICommand<Guid>;
