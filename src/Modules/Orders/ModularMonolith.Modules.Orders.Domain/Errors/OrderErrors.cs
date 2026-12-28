using ModularMonolith.Modules.Orders.Domain.Entities;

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

    /// <summary>The order has no line.</summary>
    public static Error NoLines { get; } = Error.Validation(
        code: "Orders.NoLines",
        description: "An order needs at least one order line.");

    /// <summary>The order has more lines than an order carries.</summary>
    public static Error TooManyLines { get; } = Error.Validation(
        code: "Orders.TooManyLines",
        description: $"An order carries at most {Order.MaxLines} order lines.");

    /// <summary>A line's quantity is outside the range an order accepts.</summary>
    public static Error QuantityOutOfRange { get; } = Error.Validation(
        code: "Orders.QuantityOutOfRange",
        description: "A quantity must be a whole number between 1 and 10000.");

    /// <summary>
    /// A line's price is below zero. The Catalog gives the price, so this is no mistake of the caller and
    /// not a validation error.
    /// </summary>
    public static Error LinePriceNegative { get; } = Error.Failure(
        code: "Orders.LinePriceNegative",
        description: "A price of an order line must not be negative.");

    /// <summary>The Catalog refused at least one of the order's products.</summary>
    public static Error ProductsCannotBeOrdered { get; } = Error.Conflict(
        code: "Orders.ProductsCannotBeOrdered",
        description: "One or more products cannot be ordered.");

    /// <summary>
    /// Two lines name the same product. The description names it, because a validation failure reaches
    /// the caller as its description only.
    /// </summary>
    /// <param name="productId">The repeated product.</param>
    /// <returns>The error that names the product.</returns>
    public static Error ProductRepeated(Guid productId) => Error.Validation(
        code: "Orders.ProductRepeated",
        description: $"The product {productId} is named on more than one line.");

    /// <summary>
    /// <see cref="ProductsCannotBeOrdered"/> naming every refused product with its own reason, under
    /// <see cref="RefusedProduct.MetadataKey"/>.
    /// </summary>
    /// <param name="products">The refused products.</param>
    /// <returns>The catalog error carrying the products.</returns>
    public static Error ProductsCannotBeOrderedFor(IReadOnlyCollection<RefusedProduct> products) => Error.Conflict(
        code: ProductsCannotBeOrdered.Code,
        description: ProductsCannotBeOrdered.Description,
        metadata: new Dictionary<string, object> { [RefusedProduct.MetadataKey] = products });
}
