// SAMPLE: delete this file when you build your own module.
namespace ModularMonolith.Modules.ModuleName.Api;

/// <summary>The body of the place request.</summary>
/// <param name="Reference">The caller's reference.</param>
/// <param name="PlacedOn">When the item was placed.</param>
public sealed record PlaceEntityNameRequest(string Reference, DateTimeOffset PlacedOn);

/// <summary>The body of a successful place response.</summary>
/// <param name="Id">The identifier of the new aggregate.</param>
public sealed record PlaceEntityNameResponse(Guid Id);
