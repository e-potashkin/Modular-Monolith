namespace ModularMonolith.Modules.Catalog.Domain.Entities;

/// <summary>Whether a product can still be ordered. The numbers are stored; do not renumber them.</summary>
public enum ProductStatus
{
    /// <summary>The product can be ordered. Every product starts here.</summary>
    Active = 0,

    /// <summary>The product can no longer be ordered. Discontinued is final.</summary>
    Discontinued = 1,
}
