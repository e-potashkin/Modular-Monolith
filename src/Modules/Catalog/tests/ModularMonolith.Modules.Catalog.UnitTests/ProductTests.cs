using ErrorOr;
using ModularMonolith.Modules.Catalog.Domain.Entities;
using ModularMonolith.Modules.Catalog.Domain.Errors;
using ModularMonolith.Modules.Catalog.Domain.Events;

namespace ModularMonolith.Modules.Catalog.UnitTests;

/// <summary>The product aggregate: one factory that refuses a wrong product, and one transition that returns its reason.</summary>
public sealed class ProductTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 15, 0, TimeSpan.Zero);

    [Test]
    public async Task Adding_a_product_creates_it_active_with_a_v7_identifier_and_records_it()
    {
        var product = Product.Add("Product 0001", 19.99m, Now).Value;

        await Assert.That(product.Id.Version).IsEqualTo(7);
        await Assert.That(product.Name.Value).IsEqualTo("Product 0001");
        await Assert.That(product.Price.Value).IsEqualTo(19.99m);
        await Assert.That(product.Status).IsEqualTo(ProductStatus.Active);

        var raised = (ProductAdded)product.DomainEvents.Single();
        await Assert.That(raised.ProductId).IsEqualTo(product.Id);
        await Assert.That(raised.OccurredOn).IsEqualTo(Now);
    }

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments(null)]
    public async Task A_blank_name_is_refused(string? name) =>
        await Assert.That(Reasons(name!, 1m)).IsEquivalentTo([ProductErrors.ProductNameOutOfRange]);

    [Test]
    public async Task A_name_of_201_characters_is_refused_and_200_is_accepted()
    {
        await Assert.That(Reasons(new string('x', 201), 1m)).IsEquivalentTo([ProductErrors.ProductNameOutOfRange]);
        await Assert.That(Reasons(new string('x', 200), 1m)).IsEmpty();
    }

    [Test]
    public async Task A_negative_price_is_refused_and_zero_is_accepted()
    {
        await Assert.That(Reasons("Product 0001", -0.01m)).IsEquivalentTo([ProductErrors.ProductPriceNegative]);
        await Assert.That(Reasons("Product 0001", 0m)).IsEmpty();
    }

    [Test]
    public async Task Every_reason_is_reported_at_once() =>
        await Assert.That(Reasons("a\0b", -1m))
            .IsEquivalentTo([ProductErrors.ProductNameHoldsNul, ProductErrors.ProductPriceNegative]);

    [Test]
    public async Task Discontinuing_an_active_product_moves_it_and_records_it()
    {
        var product = Active();

        var result = product.Discontinue(Now);

        await Assert.That(result.IsError).IsFalse();
        await Assert.That(product.Status).IsEqualTo(ProductStatus.Discontinued);

        var raised = (ProductDiscontinued)product.DomainEvents.Single();
        await Assert.That(raised.ProductId).IsEqualTo(product.Id);
        await Assert.That(raised.OccurredOn).IsEqualTo(Now);
    }

    /// <summary>Discontinued is final, and the refused move raises nothing.</summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task Discontinuing_a_discontinued_product_is_refused_and_changes_nothing()
    {
        var product = Active();
        product.Discontinue(Now);
        product.ClearDomainEvents();

        var result = product.Discontinue(Now.AddMinutes(1));

        await Assert.That(result.FirstError).IsEqualTo(ProductErrors.ProductAlreadyDiscontinued);
        await Assert.That(product.Status).IsEqualTo(ProductStatus.Discontinued);
        await Assert.That(product.DomainEvents).IsEmpty();
    }

    /// <summary>The other modules hear of a deleted product as one that is discontinued.</summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task Deleting_an_active_product_discontinues_it_and_records_it()
    {
        var product = Active();

        product.Delete(Now);

        await Assert.That(product.Status).IsEqualTo(ProductStatus.Discontinued);
        var raised = (ProductDiscontinued)product.DomainEvents.Single();
        await Assert.That(raised.ProductId).IsEqualTo(product.Id);
        await Assert.That(raised.OccurredOn).IsEqualTo(Now);
    }

    [Test]
    public async Task Deleting_a_discontinued_product_records_nothing_again()
    {
        var product = Active();
        product.Discontinue(Now);
        product.ClearDomainEvents();

        product.Delete(Now.AddMinutes(1));

        await Assert.That(product.DomainEvents).IsEmpty();
    }

    [Test]
    public async Task Each_error_has_its_own_code_and_type()
    {
        await Assert.That(ProductErrors.ProductNotFound.Code).IsEqualTo("Catalog.ProductNotFound");
        await Assert.That(ProductErrors.ProductNotFound.Type).IsEqualTo(ErrorType.NotFound);
        await Assert.That(ProductErrors.ProductAlreadyDiscontinued.Code).IsEqualTo("Catalog.ProductAlreadyDiscontinued");
        await Assert.That(ProductErrors.ProductAlreadyDiscontinued.Type).IsEqualTo(ErrorType.Conflict);
    }

    private static List<Error> Reasons(string name, decimal price) => Product.Add(name, price, Now).ErrorsOrEmptyList;

    private static Product Active()
    {
        var product = Product.Add("Product 0001", 19.99m, Now).Value;
        product.ClearDomainEvents();
        return product;
    }
}
