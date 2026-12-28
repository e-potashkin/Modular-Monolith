using ModularMonolith.Modules.Orders.Domain.Errors;

namespace ModularMonolith.Modules.Orders.Domain.ValueObjects;

/// <summary>
/// How many of one product an order line carries. It is built only through <see cref="Create"/>, so
/// a quantity that exists is in range, whichever path built it.
/// </summary>
public sealed record Quantity
{
    private const int Min = 1;
    private const int Max = 10000;

    private Quantity(int value) => Value = value;

    /// <summary>The number of units.</summary>
    public int Value { get; }

    /// <summary>Builds a quantity, or says why the number is not one.</summary>
    /// <param name="value">The number of units.</param>
    /// <returns>The quantity, or <see cref="OrderErrors.QuantityOutOfRange"/>.</returns>
    public static ErrorOr<Quantity> Create(int value) =>
        value is >= Min and <= Max ? new Quantity(value) : OrderErrors.QuantityOutOfRange;
}
