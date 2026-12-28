using ModularMonolith.Modules.Catalog.Domain.Errors;
using ModularMonolith.Modules.Catalog.Domain.Events;
using ModularMonolith.Modules.Catalog.Domain.ValueObjects;

namespace ModularMonolith.Modules.Catalog.Domain.Entities;

/// <summary>
/// The product aggregate root. It is built only through <see cref="Add"/> and changes only
/// through <see cref="Discontinue"/> and <see cref="Delete"/>.
/// </summary>
public sealed class Product : AggregateRoot
{
    private Product(ProductName name, Price price)
    {
        Name = name;
        Price = price;
        Status = ProductStatus.Active;
    }

    // Required by EF Core when it materialises a stored row.
    private Product()
    {
        Name = null!;
        Price = null!;
    }

    /// <summary>
    /// The product's name. No two products share one, whatever the capitals: a unique index holds
    /// that rule.
    /// </summary>
    public ProductName Name { get; private set; }

    /// <summary>The price of one unit. It is set when the product is added and never changes.</summary>
    public Price Price { get; private set; }

    /// <summary>Whether the product can still be ordered.</summary>
    public ProductStatus Status { get; private set; }

    /// <summary>
    /// Creates an active product and records that it was added, or says every reason why it cannot
    /// exist. The command's validator tells a caller the same reasons earlier; this guards every other
    /// path.
    /// </summary>
    /// <param name="name">The product's name: see <see cref="ProductName.Create"/>.</param>
    /// <param name="price">The price of one unit: see <see cref="ValueObjects.Price.Create"/>.</param>
    /// <param name="occurredOn">When the product was added.</param>
    /// <returns>The new product, carrying a <see cref="ProductAdded"/> event, or the reasons it is refused.</returns>
    public static ErrorOr<Product> Add(string name, decimal price, DateTimeOffset occurredOn)
    {
        var productName = ProductName.Create(name);
        var unitPrice = Price.Create(price);
        if (productName.IsError || unitPrice.IsError)
        {
            return [.. productName.ErrorsOrEmptyList, .. unitPrice.ErrorsOrEmptyList];
        }

        var product = new Product(productName.Value, unitPrice.Value);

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

    /// <summary>
    /// Makes the product ready to be removed. A deleted product is a discontinued one first, so
    /// everyone who listens hears that it can no longer be ordered. No product refuses this.
    /// </summary>
    /// <param name="occurredOn">When the product was deleted.</param>
    public void Delete(DateTimeOffset occurredOn)
    {
        // A product that is discontinued already refuses the move and raises nothing: the others
        // were told then.
        _ = Discontinue(occurredOn);
    }
}
