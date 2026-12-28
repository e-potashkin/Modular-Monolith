using FluentValidation;
using ModularMonolith.Modules.Catalog.Domain.ValueObjects;

namespace ModularMonolith.Modules.Catalog.Application.Commands.AddProduct;

/// <summary>
/// Checks a new product before the handler runs, and reports every failure in one pass.
/// <see cref="ProductName"/> and <see cref="Price"/> hold the rules and the messages.
/// </summary>
public sealed class AddProductCommandValidator : AbstractValidator<AddProductCommand>
{
    /// <summary>Declares the rules.</summary>
    public AddProductCommandValidator()
    {
        RuleFor(command => command.Name).Custom((name, context) =>
            ProductName.Create(name).ErrorsOrEmptyList.ForEach(error => context.AddFailure(error.Description)));

        RuleFor(command => command.Price).Custom((price, context) =>
            Price.Create(price).ErrorsOrEmptyList.ForEach(error => context.AddFailure(error.Description)));
    }
}
