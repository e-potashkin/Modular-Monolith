namespace ModularMonolith.Modules.Orders.Domain.Errors;

/// <summary>Why a product cannot be ordered.</summary>
public enum RefusalReason
{
    /// <summary>The Catalog does not hold the product.</summary>
    NotHeld,

    /// <summary>The Catalog has discontinued the product.</summary>
    Discontinued,
}
