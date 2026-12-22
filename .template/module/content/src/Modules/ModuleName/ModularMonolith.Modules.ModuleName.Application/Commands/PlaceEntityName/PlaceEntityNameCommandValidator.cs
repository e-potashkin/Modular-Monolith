// SAMPLE: delete this file when you build your own module.
using FluentValidation;
using ModularMonolith.Modules.ModuleName.Domain.Entities;

namespace ModularMonolith.Modules.ModuleName.Application.Commands.PlaceEntityName;

/// <summary>Checks the command before the handler runs. The validation behaviour turns a failure into an error result.</summary>
public sealed class PlaceEntityNameCommandValidator : AbstractValidator<PlaceEntityNameCommand>
{
    /// <summary>Declares the rules.</summary>
    public PlaceEntityNameCommandValidator()
    {
        RuleFor(command => command.Name)
            .NotEmpty()
            .MaximumLength(EntityName.NameMaxLength)
            .Must(name => name is null || !name.Contains('\0', StringComparison.Ordinal))
            .WithMessage("A name must not contain a NUL character.");
    }
}
