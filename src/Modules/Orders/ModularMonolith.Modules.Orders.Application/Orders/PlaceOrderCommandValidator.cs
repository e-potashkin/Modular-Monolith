// SAMPLE: delete this file when you build your own module.
using FluentValidation;
using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Order;

namespace ModularMonolith.Modules.Orders.Application;

/// <summary>Checks the command before the handler runs. The validation behaviour turns a failure into an error result.</summary>
public sealed class PlaceOrderCommandValidator : AbstractValidator<PlaceOrderCommand>
{
    /// <summary>Declares the rules.</summary>
    public PlaceOrderCommandValidator()
    {
        RuleFor(command => command.Reference).NotEmpty().MaximumLength(Aggregate.ReferenceMaxLength);
    }
}
