// SAMPLE: delete this file when you build your own module.
using System.Text.Json.Serialization;

namespace ModularMonolith.Contracts.ModuleName.Requests;

/// <summary>The body of the place request.</summary>
/// <param name="Name">The item's name.</param>
/// <param name="PlacedOn">When the item was placed. Required: a missing moment is refused rather than read as year 1.</param>
public sealed record PlaceEntityNameRequest(string Name, [property: JsonRequired] DateTimeOffset PlacedOn);
