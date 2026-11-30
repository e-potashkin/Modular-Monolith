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
    /// <summary>
    /// The aggregate is stored, but the follow-up work for it did not finish.
    /// <para>
    /// The description reports the fact and advises nothing, deliberately. Advice in an error
    /// must match what the command can actually survive, and this sample is <b>not</b> retry-safe:
    /// its factory says so, and two identical requests create two rows. Telling the caller to
    /// send it again would hand them a duplicate. Make the command retry-safe first, then say so
    /// here; the Orders module is the worked example of both.
    /// </para>
    /// </summary>
    public static Error FollowUpIncomplete { get; } = Error.Failure(
        code: "ModuleName.FollowUpIncomplete",
        description: "The record was stored, but its follow-up work is incomplete. Read it back before acting on it.");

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
