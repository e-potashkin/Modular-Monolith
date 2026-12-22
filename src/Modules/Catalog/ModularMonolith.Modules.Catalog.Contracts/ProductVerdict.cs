namespace ModularMonolith.Modules.Catalog.Contracts;

/// <summary>
/// The Catalog's answer about one product. It is exactly one of the three cases below, and only a
/// product that can be ordered has a price to read.
/// </summary>
public abstract record ProductVerdict
{
    // Private, so the three nested cases are the only ones.
    private ProductVerdict(Guid productId) => ProductId = productId;

    /// <summary>The product the verdict is about.</summary>
    public Guid ProductId { get; }

    /// <summary>The product can be ordered.</summary>
    /// <param name="ProductId">The product.</param>
    /// <param name="Price">The price of one unit.</param>
    public sealed record CanBeOrdered(Guid ProductId, decimal Price) : ProductVerdict(ProductId);

    /// <summary>The Catalog does not hold the product.</summary>
    /// <param name="ProductId">The product.</param>
    public sealed record NotHeld(Guid ProductId) : ProductVerdict(ProductId);

    /// <summary>The Catalog holds the product and has discontinued it.</summary>
    /// <param name="ProductId">The product.</param>
    public sealed record Discontinued(Guid ProductId) : ProductVerdict(ProductId);
}
