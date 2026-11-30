// SAMPLE: delete this file when you build your own module.
using FluentValidation;
using Aggregate = global::ModularMonolith.Modules.ModuleName.Domain.Entities.EntityName;

namespace ModularMonolith.Modules.ModuleName.Application.Commands.PlaceEntityName;

/// <summary>Checks the command before the handler runs. The validation behaviour turns a failure into an error result.</summary>
public sealed class PlaceEntityNameCommandValidator : AbstractValidator<PlaceEntityNameCommand>
{
    /// <summary>Declares the rules.</summary>
    public PlaceEntityNameCommandValidator()
    {
        RuleFor(command => command.Reference).NotEmpty().MaximumLength(Aggregate.ReferenceMaxLength);
    }
}
