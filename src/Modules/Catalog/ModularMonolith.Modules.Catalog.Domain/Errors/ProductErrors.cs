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

    /// <summary>A product's name is its own, so a repeated request does not add a second one.</summary>
    public static Error ProductNameTaken { get; } = Error.Conflict(
        code: "Catalog.ProductNameTaken",
        description: "Another product already has this name.");

    /// <summary>The product is already discontinued, and discontinued is final.</summary>
    public static Error ProductAlreadyDiscontinued { get; } = Error.Conflict(
        code: "Catalog.ProductAlreadyDiscontinued",
        description: "The product is already discontinued.");
}
