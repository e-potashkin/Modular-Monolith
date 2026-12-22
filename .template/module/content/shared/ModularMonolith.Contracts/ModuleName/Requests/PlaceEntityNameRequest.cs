// SAMPLE: delete this file when you build your own module.
namespace ModularMonolith.Contracts.ModuleName.Requests;

/// <summary>The body of the place request.</summary>
/// <param name="Name">The item's name.</param>
/// <param name="PlacedOn">When the item was placed.</param>
public sealed record PlaceEntityNameRequest(string Name, DateTimeOffset PlacedOn);
