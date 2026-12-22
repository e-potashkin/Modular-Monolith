namespace ModularMonolith.Modules.Orders.Domain.Errors;

/// <summary>
/// The module's one error catalog. A handler returns these values rather than building an
/// <see cref="Error"/> at the call site, so one code never carries two descriptions. The module
/// maps no status codes: the controller maps each type.
/// </summary>
public static class OrderErrors
{
    /// <summary>No order has the requested identifier.</summary>
    public static Error OrderNotFound { get; } = Error.NotFound(
        code: "Orders.OrderNotFound",
        description: "No order has the requested identifier.");

    /// <summary>The order's status does not allow the requested move.</summary>
    public static Error StateTransitionNotAllowed { get; } = Error.Conflict(
        code: "Orders.StateTransitionNotAllowed",
        description: "The order's current status does not allow this change.");

    /// <summary>The Catalog refused at least one of the order's products.</summary>
    public static Error ProductsCannotBeOrdered { get; } = Error.Conflict(
        code: "Orders.ProductsCannotBeOrdered",
        description: "One or more products cannot be ordered.");

    /// <summary>
    /// <see cref="ProductsCannotBeOrdered"/> naming every refused product with its own reason, under
    /// the <c>products</c> metadata key.
    /// </summary>
    /// <param name="products">The refused products.</param>
    /// <returns>The catalog error carrying the products.</returns>
    public static Error ProductsCannotBeOrderedFor(IReadOnlyCollection<RefusedProduct> products) => Error.Conflict(
        code: ProductsCannotBeOrdered.Code,
        description: ProductsCannotBeOrdered.Description,
        metadata: new Dictionary<string, object> { ["products"] = products });
}
