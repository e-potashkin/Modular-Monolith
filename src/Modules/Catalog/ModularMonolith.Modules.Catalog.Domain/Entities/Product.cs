using ModularMonolith.Modules.Catalog.Domain.Errors;
using ModularMonolith.Modules.Catalog.Domain.Events;

namespace ModularMonolith.Modules.Catalog.Domain.Entities;

/// <summary>
/// The product aggregate root. It is built only through <see cref="Add"/> and changes only
/// through <see cref="Discontinue"/>.
/// </summary>
public sealed class Product : AggregateRoot
{
    /// <summary>The longest name the module accepts.</summary>
    public const int NameMaxLength = 200;

    private Product(string name, decimal price)
    {
        Name = name;
        Price = price;
        Status = ProductStatus.Active;
    }

    // Required by EF Core when it materialises a stored row.
    private Product()
    {
        Name = string.Empty;
    }

    /// <summary>
    /// The product's name. No two products share one, whatever the capitals: a unique index holds
    /// that rule.
    /// </summary>
    public string Name { get; private set; }

    /// <summary>The price of one unit. It is set when the product is added and never changes.</summary>
    public decimal Price { get; private set; }

    /// <summary>Whether the product can still be ordered.</summary>
    public ProductStatus Status { get; private set; }

    /// <summary>
    /// Creates an active product and records that it was added, or says every reason why it cannot
    /// exist. The command's validator tells a caller the same reasons earlier; this guards every other
    /// path. Spaces around the name are dropped.
    /// </summary>
    /// <param name="name">The product's name: 1 to <see cref="NameMaxLength"/> characters, not blank.</param>
    /// <param name="price">The price of one unit. It must not be negative.</param>
    /// <param name="occurredOn">When the product was added.</param>
    /// <returns>The new product, carrying a <see cref="ProductAdded"/> event, or the reasons it is refused.</returns>
    public static ErrorOr<Product> Add(string name, decimal price, DateTimeOffset occurredOn)
    {
        List<Error> errors = [];
        if (string.IsNullOrWhiteSpace(name) || name.Length > NameMaxLength)
        {
            errors.Add(ProductErrors.ProductNameOutOfRange);
        }

        if (name is not null && name.Contains('\0', StringComparison.Ordinal))
        {
            errors.Add(ProductErrors.ProductNameHoldsNul);
        }

        if (price < 0)
        {
            errors.Add(ProductErrors.ProductPriceNegative);
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        var product = new Product(name!.Trim(), price);

        // The unit of work dispatches this after it commits; see DomainEventDispatchInterceptor.
        product.Raise(new ProductAdded(product.Id, occurredOn));
        return product;
    }

    /// <summary>
    /// Moves the product to discontinued and records it. A refused move changes nothing and
    /// raises nothing.
    /// </summary>
    /// <param name="occurredOn">When the product was discontinued.</param>
    /// <returns>Success, or the reason the move is refused.</returns>
    public ErrorOr<Success> Discontinue(DateTimeOffset occurredOn)
    {
        if (Status == ProductStatus.Discontinued)
        {
            return ProductErrors.ProductAlreadyDiscontinued;
        }

        Status = ProductStatus.Discontinued;
        Raise(new ProductDiscontinued(Id, occurredOn));
        return Result.Success;
    }
}
