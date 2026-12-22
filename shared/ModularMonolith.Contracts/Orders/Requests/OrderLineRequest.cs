using System.Text.Json.Serialization;

namespace ModularMonolith.Contracts.Orders.Requests;

/// <summary>One line of a place request.</summary>
/// <param name="ProductId">The product's identifier. Required: a missing one is refused rather than read as an empty identifier.</param>
/// <param name="Quantity">How many of the product the order carries.</param>
public sealed record OrderLineRequest([property: JsonRequired] Guid ProductId, int Quantity);
