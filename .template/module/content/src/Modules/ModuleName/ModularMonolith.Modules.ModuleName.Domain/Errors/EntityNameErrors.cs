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
    /// <summary>The item is already closed, and closed is final.</summary>
    public static Error AlreadyClosed { get; } = Error.Conflict(
        code: "ModuleName.AlreadyClosed",
        description: "The item is already closed.");
}
