// SAMPLE: delete this file when you build your own module.
namespace ModularMonolith.Contracts.ModuleName.Responses;

/// <summary>The body of a successful place response.</summary>
/// <param name="Id">The identifier of the new aggregate.</param>
public sealed record PlaceEntityNameResponse(Guid Id);
