namespace ModularMonolith.Modules.Catalog.Contracts;

/// <summary>
/// Tells another module which products are available: the Catalog holds the product and still sells
/// it, so it can be ordered. It says nothing about stock. The Catalog implements and registers it.
/// </summary>
public interface IProductAvailabilityService
{
    /// <summary>Checks, for each product, whether it is available, and at what price. One call covers the whole set.</summary>
    /// <param name="productIds">The products to ask about.</param>
    /// <param name="cancellationToken">Observed while the products are read.</param>
    /// <returns>One answer for each requested identifier, in the order requested.</returns>
    Task<IReadOnlyList<ProductAvailability>> CheckAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken);
}
