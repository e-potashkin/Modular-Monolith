using ModularMonolith.Modules.Orders.Domain.Errors;

namespace ModularMonolith.Modules.Orders.Domain.ValueObjects;

/// <summary>
/// One line of an order. It is built only through <see cref="Create"/> and never changes. Two lines
/// with the same content are equal.
/// </summary>
public sealed record OrderLine
{
    private OrderLine(Guid productId, Quantity quantity, decimal price)
    {
        ProductId = productId;
        Quantity = quantity;
        Price = price;
    }

    /// <summary>The product's identifier in the Catalog.</summary>
    public Guid ProductId { get; }

    /// <summary>How many of the product the order carries.</summary>
    public Quantity Quantity { get; }

    /// <summary>The price of one unit when the order was placed.</summary>
    public decimal Price { get; }

    /// <summary>Builds a line, or says why it cannot exist.</summary>
    /// <param name="productId">The product's identifier in the Catalog.</param>
    /// <param name="quantity">How many of the product the order carries.</param>
    /// <param name="price">The price of one unit, as the Catalog answered it. It must not be negative.</param>
    /// <returns>The line, or <see cref="OrderErrors.LinePriceNegative"/>.</returns>
    public static ErrorOr<OrderLine> Create(Guid productId, Quantity quantity, decimal price) =>
        price >= 0 ? new OrderLine(productId, quantity, price) : OrderErrors.LinePriceNegative;
}
