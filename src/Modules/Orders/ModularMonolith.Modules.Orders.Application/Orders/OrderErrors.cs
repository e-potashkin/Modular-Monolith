using ErrorOr;

namespace ModularMonolith.Modules.Orders.Application;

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

    /// <summary>
    /// <see cref="FollowUpIncomplete"/> naming the order that is stored but incomplete, under the
    /// <c>orderId</c> metadata key. The code and description stay the catalog's.
    /// </summary>
    /// <param name="orderId">The stored order.</param>
    /// <returns>The catalog error carrying the order identifier.</returns>
    internal static Error FollowUpIncompleteFor(Guid orderId) => Error.Failure(
        code: FollowUpIncomplete.Code,
        description: FollowUpIncomplete.Description,
        metadata: new Dictionary<string, object> { ["orderId"] = orderId });
}
