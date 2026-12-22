using FluentValidation;

namespace ModularMonolith.Modules.Catalog.Application.Queries.ListProducts;

/// <summary>
/// Checks the shape of the page asked for, so a page out of bounds reads nothing. A query takes a
/// validator only for the shape of its input, never for a business rule.
/// </summary>
public sealed class ListProductsQueryValidator : AbstractValidator<ListProductsQuery>
{
    private const int MaxPageSize = 100;

    /// <summary>Declares the rules.</summary>
    public ListProductsQueryValidator()
    {
        RuleFor(query => query.Page)
            .GreaterThanOrEqualTo(1)
            .WithMessage("A page number must be at least 1.");

        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, MaxPageSize)
            .WithMessage($"A page size must be between 1 and {MaxPageSize}.");
    }
}
