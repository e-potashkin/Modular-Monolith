using FluentValidation;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;
using ModularMonolith.Modules.Orders.Domain.ValueObjects;

namespace ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder;

/// <summary>
/// Checks the command's shape and ranges before the handler runs, and reports every failure in
/// one pass. The validation behaviour turns a failure into an error result.
/// </summary>
public sealed class PlaceOrderCommandValidator : AbstractValidator<PlaceOrderCommand>
{
    /// <summary>Declares the rules.</summary>
    public PlaceOrderCommandValidator()
    {
        // Order.Place and Quantity.Create hold these rules. They are repeated here so that a caller
        // reads every reason at once, before the Catalog is asked. The limits and the messages are
        // the domain's.
        RuleFor(command => command.Lines)
            .NotEmpty()
            .WithMessage(OrderErrors.NoLines.Description)
            .Must(lines => lines is null || lines.Count <= Order.MaxLines)
            .WithMessage(OrderErrors.TooManyLines.Description);

        RuleForEach(command => command.Lines)
            .NotNull()
            .WithMessage("An order line must not be null.")
            .ChildRules(line => line.RuleFor(l => l.Quantity)
                .Must(quantity => Quantity.Create(quantity).IsSuccess)
                .WithMessage(OrderErrors.QuantityOutOfRange.Description));

        RuleFor(command => command.Lines)
            .Custom((lines, context) =>
            {
                if (lines is null)
                {
                    return;
                }

                var repeated = lines
                    .Where(line => line is not null)
                    .GroupBy(line => line.ProductId)
                    .Where(group => group.Count() > 1)
                    .Select(group => group.Key);

                foreach (var productId in repeated)
                {
                    // The message names the product: the validation behaviour keeps no other detail.
                    context.AddFailure(OrderErrors.ProductRepeated(productId).Description);
                }
            });
    }
}
