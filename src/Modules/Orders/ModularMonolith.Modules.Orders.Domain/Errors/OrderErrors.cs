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

    /// <summary>The order is stored, but the follow-up work for it did not finish.</summary>
    public static Error FollowUpIncomplete { get; } = Error.Failure(
        code: "Orders.FollowUpIncomplete",
        description: "The order is stored, but its follow-up work is incomplete. Retry the same request.");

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
    /// The order's new status is stored, but the follow-up work for the move did not finish.
    /// </summary>
    /// <remarks>
    /// This is the transition path's own code rather than <see cref="FollowUpIncomplete"/>, because
    /// the two carry different advice and one code never carries two descriptions. A placement is
    /// retry-safe, so its answer tells the caller to send the same request again. A transition is
    /// not: AC-06 refuses a repeated move, so re-sending it answers
    /// <see cref="StateTransitionNotAllowed"/> rather than re-running the owed work. The caller is
    /// told what is true — the move happened, its follow-up did not — and nothing more.
    /// </remarks>
    public static Error TransitionFollowUpIncomplete { get; } = Error.Failure(
        code: "Orders.TransitionFollowUpIncomplete",
        description: "The order's new status is stored, but its follow-up work is incomplete. The move itself will not be repeated; read the order again.");

    /// <summary>
    /// <see cref="FollowUpIncomplete"/> naming the order that is stored but incomplete, under the
    /// <c>orderId</c> metadata key. The code and description stay the catalog's.
    /// </summary>
    /// <param name="orderId">The stored order.</param>
    /// <returns>The catalog error carrying the order identifier.</returns>
    public static Error FollowUpIncompleteFor(Guid orderId) => Carrying(FollowUpIncomplete, orderId);

    /// <summary>
    /// <see cref="TransitionFollowUpIncomplete"/> naming the order whose move is stored but whose
    /// follow-up work is incomplete, under the <c>orderId</c> metadata key.
    /// </summary>
    /// <param name="orderId">The order whose move is stored.</param>
    /// <returns>The catalog error carrying the order identifier.</returns>
    public static Error TransitionFollowUpIncompleteFor(Guid orderId) => Carrying(TransitionFollowUpIncomplete, orderId);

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

    private static Error Carrying(Error error, Guid orderId) => Error.Failure(
        code: error.Code,
        description: error.Description,
        metadata: new Dictionary<string, object> { ["orderId"] = orderId });
}
