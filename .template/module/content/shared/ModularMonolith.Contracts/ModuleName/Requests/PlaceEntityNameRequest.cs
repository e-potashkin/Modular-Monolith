// SAMPLE: delete this file when you build your own module.
namespace ModularMonolith.Contracts.ModuleName.Requests;

/// <summary>The body of the place request.</summary>
/// <param name="Reference">The caller's reference.</param>
/// <param name="PlacedOn">When the item was placed.</param>
public sealed record PlaceEntityNameRequest(string Reference, DateTimeOffset PlacedOn);
