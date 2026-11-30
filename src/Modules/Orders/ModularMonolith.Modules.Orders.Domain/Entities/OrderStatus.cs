namespace ModularMonolith.Modules.Orders.Domain.Entities;

/// <summary>Where an order stands in its lifecycle.</summary>
public enum OrderStatus
{
    /// <summary>The order was recorded and awaits a decision.</summary>
    Placed,

    /// <summary>The order was confirmed.</summary>
    Confirmed,

    /// <summary>The order was cancelled.</summary>
    Cancelled,
}
