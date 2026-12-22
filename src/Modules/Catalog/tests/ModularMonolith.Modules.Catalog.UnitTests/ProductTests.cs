using ErrorOr;
using ModularMonolith.Modules.Catalog.Domain.Entities;
using ModularMonolith.Modules.Catalog.Domain.Errors;
using ModularMonolith.Modules.Catalog.Domain.Events;

namespace ModularMonolith.Modules.Catalog.UnitTests;

/// <summary>The product aggregate: one factory that checks nothing, and one transition that returns its reason.</summary>
public sealed class ProductTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 15, 0, TimeSpan.Zero);

    [Test]
    public async Task Adding_a_product_creates_it_active_with_a_v7_identifier_and_records_it()
    {
        var product = Product.Add("Product 0001", 19.99m, Now);

        await Assert.That(product.Id.Version).IsEqualTo(7);
        await Assert.That(product.Name).IsEqualTo("Product 0001");
        await Assert.That(product.Price).IsEqualTo(19.99m);
        await Assert.That(product.Status).IsEqualTo(ProductStatus.Active);

        var raised = (ProductAdded)product.DomainEvents.Single();
        await Assert.That(raised.ProductId).IsEqualTo(product.Id);
        await Assert.That(raised.OccurredOn).IsEqualTo(Now);
    }

    [Test]
    public async Task The_factory_checks_nothing_because_the_validator_already_did()
    {
        var product = Product.Add(" ", -1m, Now);

        await Assert.That(product.Status).IsEqualTo(ProductStatus.Active);
    }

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

    /// <summary>AC-04b: discontinued is final, and the refused move raises nothing.</summary>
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

    [Test]
    public async Task Each_error_has_its_own_code_and_type()
    {
        await Assert.That(ProductErrors.ProductNotFound.Code).IsEqualTo("Catalog.ProductNotFound");
        await Assert.That(ProductErrors.ProductNotFound.Type).IsEqualTo(ErrorType.NotFound);
        await Assert.That(ProductErrors.ProductAlreadyDiscontinued.Code).IsEqualTo("Catalog.ProductAlreadyDiscontinued");
        await Assert.That(ProductErrors.ProductAlreadyDiscontinued.Type).IsEqualTo(ErrorType.Conflict);
    }

    private static Product Active()
    {
        var product = Product.Add("Product 0001", 19.99m, Now);
        product.ClearDomainEvents();
        return product;
    }
}
