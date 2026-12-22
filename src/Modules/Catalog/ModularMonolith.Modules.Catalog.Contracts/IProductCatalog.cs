namespace ModularMonolith.Modules.Catalog.Contracts;

/// <summary>What another module may ask the Catalog. The Catalog implements and registers it.</summary>
public interface IProductCatalog
{
    /// <summary>Says, for each product, whether it can be ordered. One call covers the whole set.</summary>
    /// <param name="productIds">The products to ask about.</param>
    /// <param name="cancellationToken">Observed while the products are read.</param>
    /// <returns>One verdict for each requested identifier, in the order requested.</returns>
    Task<IReadOnlyList<ProductVerdict>> GetVerdictsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken);
}
