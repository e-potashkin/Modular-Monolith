// SAMPLE: delete this file when you build your own module.
using ModularMonolith.SharedKernel.Application.Messaging;

namespace ModularMonolith.Modules.ModuleName.Application.Commands.PlaceEntityName;

/// <summary>Asks the module to place a new aggregate.</summary>
/// <param name="Reference">The caller's reference. It must not be blank and holds at most 64 characters.</param>
/// <param name="PlacedOn">When the item was placed.</param>
public sealed record PlaceEntityNameCommand(string Reference, DateTimeOffset PlacedOn) : ICommand<Guid>;
