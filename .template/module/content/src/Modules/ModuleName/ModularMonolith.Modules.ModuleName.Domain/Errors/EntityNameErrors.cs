// SAMPLE: delete this file when you build your own module.
using ModularMonolith.Modules.ModuleName.Domain.ValueObjects;

namespace ModularMonolith.Modules.ModuleName.Domain.Errors;

/// <summary>
/// The module's error catalog: every code it can answer with, in one place. A handler returns a
/// value from here rather than building an <see cref="Error"/> at the call site, so one code never
/// carries two descriptions. The catalog is Domain, not Application — the codes name business
/// outcomes, and the aggregate's own guards produce most of them.
/// </summary>
public static class EntityNameErrors
{
    /// <summary>The name is blank or too long.</summary>
    public static Error NameOutOfRange { get; } = Error.Validation(
        code: "ModuleName.NameOutOfRange",
        description: $"A name is 1 to {EntityNameName.MaxLength} characters.");

    /// <summary>The name holds a character that PostgreSQL cannot store.</summary>
    public static Error NameHoldsNul { get; } = Error.Validation(
        code: "ModuleName.NameHoldsNul",
        description: "A name must not contain a NUL character.");

    /// <summary>The item is already closed, and closed is final.</summary>
    public static Error AlreadyClosed { get; } = Error.Conflict(
        code: "ModuleName.AlreadyClosed",
        description: "The item is already closed.");
}
