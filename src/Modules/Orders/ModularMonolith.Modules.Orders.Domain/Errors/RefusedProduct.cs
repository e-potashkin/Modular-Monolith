namespace ModularMonolith.Modules.Orders.Domain.Errors;

/// <summary>One product an order was refused for. The caller receives it in the error's metadata.</summary>
/// <param name="ProductId">The product that cannot be ordered.</param>
/// <param name="Reason"><see cref="NotHeld"/> or <see cref="Discontinued"/>.</param>
public sealed record RefusedProduct(Guid ProductId, string Reason)
{
    /// <summary>The Catalog does not hold the product.</summary>
    public const string NotHeld = "notHeld";

    /// <summary>The Catalog has discontinued the product.</summary>
    public const string Discontinued = "discontinued";
}
