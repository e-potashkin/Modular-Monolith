// SAMPLE: delete this file when you build your own module.
using ModularMonolith.Modules.ModuleName.Domain.Errors;

namespace ModularMonolith.Modules.ModuleName.Domain.ValueObjects;

/// <summary>
/// The name of the item. It is built only through <see cref="Create"/>, so a name that exists is one
/// the module accepts, whichever path built it.
/// </summary>
public sealed record EntityNameName
{
    /// <summary>The longest name the module accepts.</summary>
    public const int MaxLength = 64;

    private EntityNameName(string value) => Value = value;

    /// <summary>The text of the name.</summary>
    public string Value { get; }

    /// <summary>Builds a name, or says every reason why the text is not one.</summary>
    /// <param name="value">The text: 1 to <see cref="MaxLength"/> characters, not blank.</param>
    /// <returns>The name, or the reasons it is refused.</returns>
    public static ErrorOr<EntityNameName> Create(string value)
    {
        List<Error> errors = [];
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaxLength)
        {
            errors.Add(EntityNameErrors.NameOutOfRange);
        }

        if (value is not null && value.Contains('\0', StringComparison.Ordinal))
        {
            errors.Add(EntityNameErrors.NameHoldsNul);
        }

        return errors.Count > 0 ? errors : new EntityNameName(value!);
    }
}
