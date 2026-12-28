using ModularMonolith.Modules.Catalog.Contracts;

namespace ModularMonolith.Modules.Catalog.UnitTests;

/// <summary>The shape of the module-to-module contract.</summary>
public sealed class ProductAvailabilityTests
{
    /// <summary>A caller that holds a refused product has no price to read by mistake.</summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task Only_a_product_that_can_be_ordered_carries_a_price()
    {
        var cases = typeof(ProductAvailability).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(ProductAvailability))).ToArray();

        await Assert.That(cases.Select(type => type.Name)).IsEquivalentTo(["Available", "NotHeld", "Discontinued"]);
        await Assert.That(cases.Where(type => type.GetProperty("Price") is not null).Select(type => type.Name))
            .IsEquivalentTo(["Available"]);
    }

    /// <summary>Another module takes the contract and nothing else with it.</summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task The_contracts_assembly_references_nothing_but_the_runtime()
    {
        var references = typeof(IProductAvailabilityService).Assembly.GetReferencedAssemblies().Select(reference => reference.Name!);

        await Assert.That(references.Where(name => !name.StartsWith("System.", StringComparison.Ordinal))).IsEmpty();
    }

    [Test]
    public async Task The_module_event_carries_the_product_identifier_and_nothing_else() =>
        await Assert.That(typeof(ProductDiscontinuedModuleEvent).GetProperties().Select(property => property.Name))
            .IsEquivalentTo(["ProductId"]);
}
