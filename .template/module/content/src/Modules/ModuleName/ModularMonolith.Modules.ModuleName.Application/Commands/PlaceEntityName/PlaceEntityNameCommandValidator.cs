// SAMPLE: delete this file when you build your own module.
using FluentValidation;
using ModularMonolith.Modules.ModuleName.Domain.ValueObjects;

namespace ModularMonolith.Modules.ModuleName.Application.Commands.PlaceEntityName;

/// <summary>
/// Checks the command before the handler runs, and reports every failure in one pass.
/// <see cref="EntityNameName"/> holds the rules and the messages.
/// </summary>
public sealed class PlaceEntityNameCommandValidator : AbstractValidator<PlaceEntityNameCommand>
{
    /// <summary>Declares the rules.</summary>
    public PlaceEntityNameCommandValidator()
    {
        RuleFor(command => command.Name).Custom((name, context) =>
            EntityNameName.Create(name).ErrorsOrEmptyList.ForEach(error => context.AddFailure(error.Description)));
    }
}
