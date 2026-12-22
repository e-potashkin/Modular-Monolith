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

    /// <summary>The caller's reference already names a different order.</summary>
    public static Error ReferenceAlreadyUsed { get; } = Error.Conflict(
        code: "Orders.ReferenceAlreadyUsed",
        description: "This reference already names a different order.");

    /// <summary>Another change to the order won while this one was in flight.</summary>
    public static Error OrderChangedConcurrently { get; } = Error.Conflict(
        code: "Orders.OrderChangedConcurrently",
        description: "The order was changed by another request. Read it again and retry.");

    /// <summary>An order was placed with no lines. AC-03.</summary>
    public static Error NoLines { get; } = Error.Validation(
        code: "Orders.NoLines",
        description: "An order needs at least one order line.");

    /// <summary>An order was placed with no reference to identify it by.</summary>
    public static Error ReferenceRequired { get; } = Error.Validation(
        code: "Orders.ReferenceRequired",
        description: "A caller reference is required.");

    /// <summary>The reference is longer than the column that stores it.</summary>
    public static Error ReferenceTooLong { get; } = Error.Validation(
        code: "Orders.ReferenceTooLong",
        description: $"A caller reference is at most {Order.ReferenceMaxLength} characters.");

    /// <summary>A line was placed for no items. See <see cref="QuantityNotPositiveFor"/>.</summary>
    public static Error QuantityNotPositive { get; } = Error.Validation(
        code: "Orders.QuantityNotPositive",
        description: "An order line is for at least one item.");

    /// <summary>One product is named on more than one of the order's lines.</summary>
    public static Error DuplicateProduct { get; } = Error.Validation(
        code: "Orders.DuplicateProduct",
        description: "A product may be named on only one order line.");

    /// <summary>
    /// <see cref="DuplicateProduct"/> naming the product that is repeated. The product goes in the
    /// description rather than in metadata, unlike every other <c>…For</c> helper here: AC-02b
    /// requires the caller to be told <em>which</em> product, and a validator failure reaches them
    /// through <c>ValidationBehavior</c>, which rebuilds it as
    /// <c>Error.Validation(propertyName, message)</c> and keeps no metadata. The description is
    /// the only channel. This is the one entry whose two forms state the same rule in two
    /// grammars — the rule in general, and the rule against the order in hand — and not two
    /// meanings under one code.
    /// </summary>
    /// <param name="productId">The product named on more than one line.</param>
    /// <returns>The catalog error naming the repeated product.</returns>
    public static Error DuplicateProductFor(Guid productId) => Error.Validation(
        code: DuplicateProduct.Code,
        description: $"The product {productId} is named on more than one line.");

    /// <summary>
    /// <see cref="QuantityNotPositive"/> naming the product whose line is at fault, in the
    /// description for the same reason <see cref="DuplicateProductFor"/> does.
    /// </summary>
    /// <param name="productId">The product on the offending line.</param>
    /// <returns>The catalog error naming that product.</returns>
    public static Error QuantityNotPositiveFor(Guid productId) => Error.Validation(
        code: QuantityNotPositive.Code,
        description: $"The line for product {productId} is for no items; an order line is for at least one.");
}
