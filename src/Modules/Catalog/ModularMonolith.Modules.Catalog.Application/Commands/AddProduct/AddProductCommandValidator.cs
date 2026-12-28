using FluentValidation;
using ModularMonolith.Modules.Catalog.Domain.Entities;
using ModularMonolith.Modules.Catalog.Domain.Errors;

namespace ModularMonolith.Modules.Catalog.Application.Commands.AddProduct;

/// <summary>
/// Checks a new product before the handler runs, and reports every failure in one pass.
/// <see cref="Product.Add"/> holds the rules; the limits and the messages here are the domain's.
/// </summary>
public sealed class AddProductCommandValidator : AbstractValidator<AddProductCommand>
{
    /// <summary>Declares the rules.</summary>
    public AddProductCommandValidator()
    {
        RuleFor(command => command.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name) && name.Length <= Product.NameMaxLength)
            .WithMessage(ProductErrors.ProductNameOutOfRange.Description)
            .Must(name => name is null || !name.Contains('\0', StringComparison.Ordinal))
            .WithMessage(ProductErrors.ProductNameHoldsNul.Description);

        RuleFor(command => command.Price)
            .GreaterThanOrEqualTo(0)
            .WithMessage(ProductErrors.ProductPriceNegative.Description);
    }
}
