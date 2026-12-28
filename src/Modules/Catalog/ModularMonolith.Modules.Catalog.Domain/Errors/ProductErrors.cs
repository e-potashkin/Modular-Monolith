using ModularMonolith.Modules.Catalog.Domain.ValueObjects;

namespace ModularMonolith.Modules.Catalog.Domain.Errors;

/// <summary>
/// The module's one error catalog. A handler returns these values rather than building an
/// <see cref="Error"/> at the call site, so one code never carries two descriptions. The module
/// maps no status codes: the shared base controller maps each type.
/// </summary>
public static class ProductErrors
{
    /// <summary>No product has the requested identifier.</summary>
    public static Error ProductNotFound { get; } = Error.NotFound(
        code: "Catalog.ProductNotFound",
        description: "No product has the requested identifier.");

    /// <summary>The name is blank or too long.</summary>
    public static Error ProductNameOutOfRange { get; } = Error.Validation(
        code: "Catalog.ProductNameOutOfRange",
        description: $"A product name is 1 to {ProductName.MaxLength} characters.");

    /// <summary>The name holds a character that PostgreSQL cannot store.</summary>
    public static Error ProductNameHoldsNul { get; } = Error.Validation(
        code: "Catalog.ProductNameHoldsNul",
        description: "A product name must not contain a NUL character.");

    /// <summary>The price is below zero.</summary>
    public static Error ProductPriceNegative { get; } = Error.Validation(
        code: "Catalog.ProductPriceNegative",
        description: "A price must not be negative.");

    /// <summary>A product's name is its own, so a repeated request does not add a second one.</summary>
    public static Error ProductNameTaken { get; } = Error.Conflict(
        code: "Catalog.ProductNameTaken",
        description: "Another product already has this name.");

    /// <summary>The product is already discontinued, and discontinued is final.</summary>
    public static Error ProductAlreadyDiscontinued { get; } = Error.Conflict(
        code: "Catalog.ProductAlreadyDiscontinued",
        description: "The product is already discontinued.");
}
