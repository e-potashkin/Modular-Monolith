using ModularMonolith.Modules.Catalog.Domain.Errors;

namespace ModularMonolith.Modules.Catalog.Domain.ValueObjects;

/// <summary>
/// The name of a product. It is built only through <see cref="Create"/>, so a name that exists is one
/// the module accepts, whichever path built it.
/// </summary>
public sealed record ProductName
{
    /// <summary>The longest name the module accepts.</summary>
    public const int MaxLength = 200;

    private ProductName(string value) => Value = value;

    /// <summary>The text of the name, with no spaces around it.</summary>
    public string Value { get; }

    /// <summary>Builds a name, or says every reason why the text is not one. Spaces around it are dropped.</summary>
    /// <param name="value">The text: 1 to <see cref="MaxLength"/> characters, not blank.</param>
    /// <returns>The name, or the reasons it is refused.</returns>
    public static ErrorOr<ProductName> Create(string value)
    {
        List<Error> errors = [];
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaxLength)
        {
            errors.Add(ProductErrors.ProductNameOutOfRange);
        }

        if (value is not null && value.Contains('\0', StringComparison.Ordinal))
        {
            errors.Add(ProductErrors.ProductNameHoldsNul);
        }

        return errors.Count > 0 ? errors : new ProductName(value!.Trim());
    }
}
