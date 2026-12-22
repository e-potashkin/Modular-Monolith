using ModularMonolith.Modules.Catalog.Application.Queries.ListProducts;

namespace ModularMonolith.Modules.Catalog.UnitTests;

/// <summary>AC-05b: the bounds of a page, on both sides.</summary>
public sealed class ListProductsQueryValidatorTests
{
    [Test]
    [Arguments(1, 1, true)]
    [Arguments(1, 100, true)]
    [Arguments(0, 20, false)]
    [Arguments(-1, 20, false)]
    [Arguments(1, 0, false)]
    [Arguments(1, 101, false)]
    public async Task A_page_starts_at_one_and_holds_one_to_a_hundred(int page, int pageSize, bool valid) =>
        await Assert.That(new ListProductsQueryValidator().Validate(new ListProductsQuery(page, pageSize)).IsValid)
            .IsEqualTo(valid);
}
