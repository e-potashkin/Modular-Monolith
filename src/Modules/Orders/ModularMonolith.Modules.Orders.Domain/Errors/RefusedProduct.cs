namespace ModularMonolith.Modules.Orders.Domain.Errors;

/// <summary>One product an order was refused for. The error carries it in its metadata.</summary>
/// <param name="ProductId">The product that cannot be ordered.</param>
/// <param name="Reason">Why it cannot be ordered.</param>
public sealed record RefusedProduct(Guid ProductId, RefusalReason Reason)
{
    /// <summary>The metadata key under which an error carries its refused products.</summary>
    public const string MetadataKey = "products";
}
