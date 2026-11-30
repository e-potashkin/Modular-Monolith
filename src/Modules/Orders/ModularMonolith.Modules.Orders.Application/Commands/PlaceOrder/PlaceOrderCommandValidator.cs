using FluentValidation;
using ModularMonolith.Modules.Orders.Domain.Errors;
using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Entities.Order;

namespace ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder;

/// <summary>
/// Checks the command's shape and ranges before the handler runs, and reports every failure in
/// one pass. The validation behaviour turns a failure into an error result.
/// </summary>
public sealed class PlaceOrderCommandValidator : AbstractValidator<PlaceOrderCommand>
{
    private const int MaxLines = 100;
    private const int MinQuantity = 1;
    private const int MaxQuantity = 10000;

    /// <summary>Declares the rules.</summary>
    public PlaceOrderCommandValidator()
    {
        RuleFor(command => command.Reference).NotEmpty().MaximumLength(Aggregate.ReferenceMaxLength);

        RuleFor(command => command.Lines)
            .NotEmpty()

            // AC-03 names this message and the contract publishes it as its worked example. Without
            // it the caller gets FluentValidation's default, and the `WithMessage` below binds to
            // the `Must` that precedes it, never to this rule.
            .WithMessage("An order needs at least one order line.")
            .Must(lines => lines is null || lines.Count <= MaxLines)
            .WithMessage($"An order carries at most {MaxLines} order lines.");

        RuleForEach(command => command.Lines)
            .ChildRules(line => line.RuleFor(l => l.Quantity).InclusiveBetween(MinQuantity, MaxQuantity));

        RuleFor(command => command.Lines)
            .Custom((lines, context) =>
            {
                if (lines is null)
                {
                    return;
                }

                var repeated = lines
                    .GroupBy(line => line.ProductId)
                    .Where(group => group.Count() > 1)
                    .Select(group => group.Key);

                foreach (var productId in repeated)
                {
                    // The catalog's wording, not one of this validator's own. The validator answers
                    // before the handler, so this is the only sentence a caller ever reads for
                    // AC-02b — and it is the sentence `openapi.yaml` publishes.
                    context.AddFailure(OrderErrors.DuplicateProductFor(productId).Description);
                }
            });
    }
}
