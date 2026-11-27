using ModularMonolith.Modules.Orders.Api;

namespace ModularMonolith.Modules.Orders.ApiTests;

public sealed class OrdersModuleTests
{
    [Test]
    public async Task Name_is_the_module_name()
    {
        var module = new OrdersModule();

        await Assert.That(module.Name).IsEqualTo("Orders");
    }

    [Test]
    public async Task Schema_is_the_lower_cased_name()
    {
        var module = new OrdersModule();

        await Assert.That(module.Schema).IsEqualTo("Orders".ToLowerInvariant());
    }
}
