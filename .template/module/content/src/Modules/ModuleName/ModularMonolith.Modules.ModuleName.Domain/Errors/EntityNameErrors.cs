// SAMPLE: delete this file when you build your own module.
namespace ModularMonolith.Modules.ModuleName.Domain.Errors;

/// <summary>
/// The module's error catalog: every code it can answer with, in one place. A handler returns a
/// value from here rather than building an <see cref="Error"/> at the call site, so one code never
/// carries two descriptions. The catalog is Domain, not Application — the codes name business
/// outcomes, and the aggregate's own guards produce most of them.
/// </summary>
public static class EntityNameErrors
{
    /// <summary>The aggregate is stored, but the follow-up work for it did not finish.</summary>
    public static Error FollowUpIncomplete { get; } = Error.Failure(
        code: "ModuleName.FollowUpIncomplete",
        description: "The record was stored, but its follow-up work is incomplete. Send the same request again.");

    /// <summary>
    /// <see cref="FollowUpIncomplete"/> naming the stored aggregate, under the <c>id</c> metadata
    /// key, so the caller can watch it reach a healthy state.
    /// </summary>
    /// <param name="id">The aggregate that is stored but incomplete.</param>
    /// <returns>The catalog error carrying the identifier.</returns>
    public static Error FollowUpIncompleteFor(Guid id) => Error.Failure(
        code: FollowUpIncomplete.Code,
        description: FollowUpIncomplete.Description,
        metadata: new Dictionary<string, object> { ["id"] = id });
}
