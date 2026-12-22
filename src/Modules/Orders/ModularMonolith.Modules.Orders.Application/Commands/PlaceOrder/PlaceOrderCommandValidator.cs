using FluentValidation;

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
        // Each rule carries its own message, because the contract publishes what the caller receives.
        RuleFor(command => command.Lines)
            .NotEmpty()
            .WithMessage("An order needs at least one order line.")
            .Must(lines => lines is null || lines.Count <= MaxLines)
            .WithMessage($"An order carries at most {MaxLines} order lines.");

        RuleForEach(command => command.Lines)
            .NotNull()
            .WithMessage("An order line must not be null.")
            .ChildRules(line => line.RuleFor(l => l.Quantity)
                .InclusiveBetween(MinQuantity, MaxQuantity)
                .WithMessage($"A quantity must be a whole number between {MinQuantity} and {MaxQuantity}."));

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
                    context.AddFailure($"The product {productId} is named on more than one line.");
                }
            });
    }
}
