// SAMPLE: delete this file when you build your own module.
using FluentValidation;
using ModularMonolith.Modules.ModuleName.Domain.Entities;
using ModularMonolith.Modules.ModuleName.Domain.Errors;

namespace ModularMonolith.Modules.ModuleName.Application.Commands.PlaceEntityName;

/// <summary>
/// Checks the command before the handler runs, and reports every failure in one pass.
/// <see cref="EntityName.Place"/> holds the rules; the limits and the messages here are the domain's.
/// </summary>
public sealed class PlaceEntityNameCommandValidator : AbstractValidator<PlaceEntityNameCommand>
{
    /// <summary>Declares the rules.</summary>
    public PlaceEntityNameCommandValidator()
    {
        RuleFor(command => command.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name) && name.Length <= EntityName.NameMaxLength)
            .WithMessage(EntityNameErrors.NameOutOfRange.Description)
            .Must(name => name is null || !name.Contains('\0', StringComparison.Ordinal))
            .WithMessage(EntityNameErrors.NameHoldsNul.Description);
    }
}
