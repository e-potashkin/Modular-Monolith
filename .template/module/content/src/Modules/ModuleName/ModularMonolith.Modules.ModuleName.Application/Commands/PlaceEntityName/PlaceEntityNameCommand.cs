// SAMPLE: delete this file when you build your own module.

namespace ModularMonolith.Modules.ModuleName.Application.Commands.PlaceEntityName;

/// <summary>Asks the module to place a new aggregate.</summary>
/// <param name="Name">The item's name. It must not be blank and holds at most 64 characters.</param>
/// <param name="PlacedOn">When the item was placed.</param>
public sealed record PlaceEntityNameCommand(string Name, DateTimeOffset PlacedOn) : ICommand<Guid>;
