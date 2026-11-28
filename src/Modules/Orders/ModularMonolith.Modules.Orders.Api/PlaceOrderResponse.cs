// SAMPLE: delete this file when you build your own module.
namespace ModularMonolith.Modules.Orders.Api;

/// <summary>The body of a successful place response.</summary>
/// <param name="Id">The identifier of the new aggregate.</param>
public sealed record PlaceOrderResponse(Guid Id);
