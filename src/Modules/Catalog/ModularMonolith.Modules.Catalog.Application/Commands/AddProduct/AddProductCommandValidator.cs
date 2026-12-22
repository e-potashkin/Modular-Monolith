using FluentValidation;
using ModularMonolith.Modules.Catalog.Domain.Entities;

namespace ModularMonolith.Modules.Catalog.Application.Commands.AddProduct;

/// <summary>Checks the shape of a new product before the handler runs, and reports every failure in one pass.</summary>
public sealed class AddProductCommandValidator : AbstractValidator<AddProductCommand>
{
    /// <summary>Declares the rules.</summary>
    public AddProductCommandValidator()
    {
        RuleFor(command => command.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name) && name.Length <= Product.NameMaxLength)
            .WithMessage($"A product name is 1 to {Product.NameMaxLength} characters.")
            .Must(name => name is null || !name.Contains('\0', StringComparison.Ordinal))
            .WithMessage("A product name must not contain a NUL character.");

        RuleFor(command => command.Price)
            .GreaterThanOrEqualTo(0)
            .WithMessage("A price must not be negative.");
    }
}
