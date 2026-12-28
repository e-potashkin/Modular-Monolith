using ModularMonolith.Modules.Catalog.Domain.Errors;

namespace ModularMonolith.Modules.Catalog.Domain.ValueObjects;

/// <summary>
/// The price of one unit. It is built only through <see cref="Create"/>, so a price that exists is not
/// negative, whichever path built it. The module knows no currency.
/// </summary>
public sealed record Price
{
    private Price(decimal value) => Value = value;

    /// <summary>The amount.</summary>
    public decimal Value { get; }

    /// <summary>Builds a price, or says why the amount is not one.</summary>
    /// <param name="value">The amount. It must not be negative.</param>
    /// <returns>The price, or <see cref="ProductErrors.ProductPriceNegative"/>.</returns>
    public static ErrorOr<Price> Create(decimal value) =>
        value >= 0 ? new Price(value) : ProductErrors.ProductPriceNegative;
}
