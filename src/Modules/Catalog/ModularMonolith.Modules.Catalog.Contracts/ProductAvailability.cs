namespace ModularMonolith.Modules.Catalog.Contracts;

/// <summary>
/// The Catalog's answer about one product. It is exactly one of the three cases below, and only an
/// available product has a price to read.
/// </summary>
public abstract record ProductAvailability
{
    // Private, so the three nested cases are the only ones.
    private ProductAvailability(Guid productId) => ProductId = productId;

    /// <summary>The product the answer is about.</summary>
    public Guid ProductId { get; }

    /// <summary>The Catalog holds the product and still sells it.</summary>
    /// <param name="ProductId">The product.</param>
    /// <param name="Price">The price of one unit.</param>
    public sealed record Available(Guid ProductId, decimal Price) : ProductAvailability(ProductId);

    /// <summary>The Catalog does not hold the product.</summary>
    /// <param name="ProductId">The product.</param>
    public sealed record NotHeld(Guid ProductId) : ProductAvailability(ProductId);

    /// <summary>The Catalog holds the product and has discontinued it.</summary>
    /// <param name="ProductId">The product.</param>
    public sealed record Discontinued(Guid ProductId) : ProductAvailability(ProductId);
}
